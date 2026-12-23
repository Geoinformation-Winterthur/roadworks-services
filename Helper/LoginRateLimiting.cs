using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using roadwork_portal_service.ElasticsearchLogger;

namespace roadwork_portal_service.Helper;

/// <summary>Login-only limits. No configuration changes are required to enable the defaults.</summary>
public sealed class LoginRateLimitSettings
{
    public const string PolicyName = "wikis-login-ip";
    public const string RejectedMessage = "Too many login attempts. Please try again later.";

    public bool Enabled { get; init; } = true;
    public int AccountFailures { get; init; } = 10;
    public int IpAttempts { get; init; } = 60;
    public int WindowSeconds { get; init; } = 600;
    public int MaxTrackedAccounts { get; init; } = 50000;
    public string[] TrustedProxies { get; init; } = Array.Empty<string>();

    public TimeSpan Window => TimeSpan.FromSeconds(WindowSeconds);

    private HashSet<IPAddress> trustedProxyAddresses = new();

    internal void Validate()
    {
        if (AccountFailures is < 1 or > 1000 || IpAttempts is < 1 or > 100000
            || WindowSeconds is < 1 or > 86400 || MaxTrackedAccounts is < 1 or > 100000)
            throw new InvalidOperationException("Invalid Security:LoginRateLimit settings.");

        trustedProxyAddresses = new HashSet<IPAddress>();
        foreach (var value in TrustedProxies ?? Array.Empty<string>())
        {
            if (!IPAddress.TryParse(value, out var address))
                throw new InvalidOperationException("TrustedProxies must contain exact IP addresses.");
            trustedProxyAddresses.Add(Normalize(address));
        }
    }

    private static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    internal string ClientKey(HttpContext context)
    {
        var peer = context.Connection.RemoteIpAddress;
        if (peer == null) return "unknown";
        peer = Normalize(peer);

        // Accept only the last forwarded address, and only from an explicitly trusted direct proxy.
        // That proxy must append or replace the header with its verified client address.
        if (trustedProxyAddresses.Contains(peer))
        {
            var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();
            var last = forwarded[(forwarded.LastIndexOf(',') + 1)..].Trim();
            if (IPAddress.TryParse(last, out var forwardedAddress))
                return Normalize(forwardedAddress).ToString();
        }
        return peer.ToString();
    }

    internal static void SetRetryAfter(HttpContext context, TimeSpan wait)
    {
        context.Response.Headers.RetryAfter = Math.Max(1, Math.Ceiling(wait.TotalSeconds))
            .ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>Tracks failed and in-flight attempts per normalized account, independently of IP and role.</summary>
public sealed class LoginAttemptLimiter
{
    private readonly LoginRateLimitSettings settings;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private readonly Dictionary<string, Bucket> accounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> lastRejectionLog = new();
    private long lastSweep;

    internal bool Enabled => settings.Enabled;

    public LoginAttemptLimiter(LoginRateLimitSettings settings, TimeProvider clock)
    {
        this.settings = settings;
        this.clock = clock;
        lastSweep = clock.GetTimestamp();
    }

    internal sealed class Bucket
    {
        internal readonly Queue<long> Failures = new();
        internal int Pending;
    }

    internal sealed class Attempt : IDisposable
    {
        private LoginAttemptLimiter? owner;
        private readonly string key;
        private readonly Bucket bucket;
        private bool failed;

        internal Attempt(LoginAttemptLimiter owner, string key, Bucket bucket)
        {
            this.owner = owner;
            this.key = key;
            this.bucket = bucket;
        }

        internal void MarkFailed() => failed = true;

        public void Dispose()
        {
            // Release a reservation even if the database or token generation throws.
            Interlocked.Exchange(ref owner, null)?.Complete(key, bucket, failed);
        }
    }

    private void Expire(Bucket bucket, long now)
    {
        while (bucket.Failures.TryPeek(out var timestamp)
            && clock.GetElapsedTime(timestamp, now) >= settings.Window)
            bucket.Failures.Dequeue();
    }

    internal bool TryBegin(string normalizedEmail, out Attempt? attempt, out TimeSpan retryAfter)
    {
        attempt = null;
        retryAfter = TimeSpan.Zero;
        if (!settings.Enabled) return true;

        // Hash the normalized identifier to bound stored key length and avoid retaining email addresses.
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail.Trim().ToUpperInvariant())));
        lock (gate)
        {
            var now = clock.GetTimestamp();
            if (clock.GetElapsedTime(lastSweep, now) >= TimeSpan.FromSeconds(Math.Min(60, settings.WindowSeconds)))
            {
                foreach (var pair in accounts.ToArray())
                {
                    Expire(pair.Value, now);
                    if (pair.Value.Pending == 0 && pair.Value.Failures.Count == 0)
                        accounts.Remove(pair.Key);
                }
                lastSweep = now;
            }

            if (!accounts.TryGetValue(key, out var bucket))
            {
                // Bound memory under high-cardinality abuse. Never evict active limits to admit a new key.
                if (accounts.Count >= settings.MaxTrackedAccounts)
                {
                    retryAfter = TimeSpan.FromSeconds(Math.Min(60, settings.WindowSeconds));
                    return false;
                }
                accounts.Add(key, bucket = new Bucket());
            }

            Expire(bucket, now);
            if (bucket.Failures.Count + bucket.Pending >= settings.AccountFailures)
            {
                retryAfter = bucket.Failures.TryPeek(out var first)
                    ? settings.Window - clock.GetElapsedTime(first, now)
                    : TimeSpan.FromSeconds(1);
                return false;
            }

            // Reserve a slot before accessing the database so parallel attempts cannot bypass the limit.
            bucket.Pending++;
            attempt = new Attempt(this, key, bucket);
            return true;
        }
    }

    private void Complete(string key, Bucket bucket, bool failed)
    {
        lock (gate)
        {
            var now = clock.GetTimestamp();
            Expire(bucket, now);
            bucket.Pending--;
            if (failed) bucket.Failures.Enqueue(now);
            if (bucket.Pending == 0 && bucket.Failures.Count == 0)
                accounts.Remove(key);
        }
    }

    internal void LogRejection(string reason, ILogger logger, IElasticsearchLogger elastic)
    {
        // Sample security events by reason to avoid amplifying an attack into an Elasticsearch flood.
        // Every HTTP 429 remains visible in existing request logs.
        lock (gate)
        {
            var now = clock.GetTimestamp();
            if (lastRejectionLog.TryGetValue(reason, out var last)
                && clock.GetElapsedTime(last, now) < TimeSpan.FromMinutes(1)) return;
            lastRejectionLog[reason] = now;
        }
        logger.LogWarning("Login rate limit exceeded ({Reason}).", reason);
        elastic.LogWarning($"Login_RATE_LIMITED;;{reason}");
    }
}
