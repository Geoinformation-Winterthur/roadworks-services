using System.Collections.Concurrent;
using System.Net;
using roadwork_portal_service.Helper;
using roadwork_portal_service.ElasticsearchLogger;
using Microsoft.Extensions.Logging.Abstractions;

var cases = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception(description);
    Console.WriteLine($"PASS: {description}");
    cases++;
}

var settings = new LoginRateLimitSettings { AccountFailures = 3, WindowSeconds = 10 };
settings.Validate();
var clock = new ManualClock();
var limiter = new LoginAttemptLimiter(settings, clock);
bool Fail(string account)
{
    if (!limiter.TryBegin(account, out var attempt, out _)) return false;
    using (attempt) attempt!.MarkFailed();
    return true;
}

Check(Fail(" User@example.invalid ") && Fail("user@example.invalid") && Fail("USER@example.invalid"),
    "case and whitespace variants share an account budget");
Check(!limiter.TryBegin("user@example.invalid", out _, out var retry) && retry.TotalSeconds == 10,
    "account is throttled with a Retry-After value");
Check(Fail("other@example.invalid"), "another account is independent");
clock.Advance(9);
Check(!Fail("user@example.invalid"), "rejected attempts do not extend the original window");
clock.Advance(1);
Check(Fail("user@example.invalid"), "account automatically recovers after expiry");
for (var i = 0; i < 20; i++)
{
    if (!limiter.TryBegin("success@example.invalid", out var attempt, out _))
        throw new Exception("Successful attempts must not exhaust the failure budget.");
    // A successful request does not mark its reservation as failed.
    attempt!.Dispose();
}
Check(true, "successful logins do not consume account failure budget");
var reservations = new ConcurrentBag<LoginAttemptLimiter.Attempt>();
Parallel.For(0, 40, iteration =>
{
    if (limiter.TryBegin("parallel@example.invalid", out var attempt, out _))
        reservations.Add(attempt!);
});
Check(reservations.Count == 3, "parallel requests reserve slots atomically before authentication");
Check(!limiter.TryBegin("parallel@example.invalid", out _, out _), "in-flight requests count against the account limit");
foreach (var reservation in reservations) reservation.Dispose();
Check(limiter.TryBegin("parallel@example.invalid", out var released, out _), "released reservation allows another request");
released!.Dispose();
var capacitySettings = new LoginRateLimitSettings { AccountFailures = 1, WindowSeconds = 2, MaxTrackedAccounts = 1 };
capacitySettings.Validate();
var capacity = new LoginAttemptLimiter(capacitySettings, clock);
capacity.TryBegin("one", out var held, out _);
held!.MarkFailed();
held.Dispose();
Check(!capacity.TryBegin("two", out _, out _), "capacity is bounded without evicting an active limit");
clock.Advance(2);
Check(capacity.TryBegin("two", out var afterExpiry, out _), "expired keys are reclaimed");
afterExpiry!.Dispose();
var disabled = new LoginAttemptLimiter(new LoginRateLimitSettings { Enabled = false }, clock);
Check(disabled.TryBegin("one", out var none, out _) && none == null, "explicit rollback switch disables the new account limiter");

var direct = new DefaultHttpContext();
direct.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
direct.Request.Headers["X-Forwarded-For"] = "198.51.100.5";
Check(settings.ClientKey(direct) == "192.0.2.1", "forwarded headers from unknown peers are ignored");
var proxySettings = new LoginRateLimitSettings { TrustedProxies = new[] { "192.0.2.1" } };
proxySettings.Validate();
direct.Request.Headers["X-Forwarded-For"] = "198.51.100.9, 203.0.113.8";
Check(proxySettings.ClientKey(direct) == "203.0.113.8", "only the rightmost address from a trusted direct proxy is used");
direct.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:192.0.2.1");
Check(proxySettings.ClientKey(direct) == "203.0.113.8", "IPv4 mapped proxy addresses are canonicalized");
direct.Request.Headers["X-Forwarded-For"] = "invalid";
Check(proxySettings.ClientKey(direct) == "192.0.2.1", "invalid forwarding falls back to the socket peer");
LoginRateLimitSettings.SetRetryAfter(direct, TimeSpan.FromMilliseconds(1));
Check(direct.Response.Headers.RetryAfter == "1", "Retry-After is rounded up to at least one second");
var elastic = new RecordingElasticLogger();
limiter.LogRejection("ip", NullLogger.Instance, elastic);
limiter.LogRejection("ip", NullLogger.Instance, elastic);
limiter.LogRejection("account", NullLogger.Instance, elastic);
Check(elastic.Events.SequenceEqual(new[] { "Login_RATE_LIMITED;;ip", "Login_RATE_LIMITED;;account" }),
    "security events are sampled independently and do not contain raw credentials");
clock.Advance(60);
limiter.LogRejection("ip", NullLogger.Instance, elastic);
Check(elastic.Events.Count == 3, "security events resume after sampling interval");
Console.WriteLine($"TOTAL: {cases} SUCCESS");

sealed class ManualClock : TimeProvider
{
    private long time;
    public override long TimestampFrequency => 1;
    public override long GetTimestamp() => time;
    public void Advance(long seconds) => time += seconds;
}

sealed class RecordingElasticLogger : IElasticsearchLogger
{
    internal List<string> Events { get; } = new();
    public void LogWarning(string message) => Events.Add(message);
    public void LogInformation(string message) { }
    public void LogError(string message) { }
    public void LogCritical(string message) { }
}
