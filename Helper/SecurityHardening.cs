using System.Globalization;
using System.Text;

namespace roadwork_portal_service.Helper;

/// <summary>Small, isolated security policies that do not change business data.</summary>
internal static class SecurityHardening
{
    private static bool IsEnvironment(string? actual, string expected) =>
        string.Equals(actual?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsHost(string? actual, string expected)
    {
        var host = actual?.Trim().TrimEnd('.');
        return host != null && (host.Equals(expected, StringComparison.OrdinalIgnoreCase)
            || host.StartsWith(expected + ".", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Enable Swagger only in a known test deployment or explicitly opted-in local development.
    /// Production configuration or a known production database host always overrides the opt-in.
    /// </summary>
    internal static bool EnableSwagger(string? deployment, string? databaseHosts,
        string? runtimeEnvironment, bool? explicitlyEnabled)
    {
        var hosts = (databaseHosts ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (explicitlyEnabled == false || IsEnvironment(deployment, "Production")
            || IsEnvironment(deployment, "PROD") || hosts.Any(host => IsHost(host, "wsstadt724")))
        {
            return false;
        }

        if (IsEnvironment(deployment, "Test") || IsEnvironment(runtimeEnvironment, "Test")
            || (hosts.Length > 0 && hosts.All(host => IsHost(host, "wsstadt723"))))
        {
            return true;
        }

        // A Docker image can report Development in production, so that flag alone is insufficient.
        return explicitlyEnabled == true && IsEnvironment(runtimeEnvironment, "Development")
            && (string.IsNullOrWhiteSpace(deployment) || IsEnvironment(deployment, "Development"));
    }

    /// <summary>Sanitize only diagnostic values, not the underlying credentials or identifiers.</summary>
    internal static string LogField(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        const int maxLength = 256;
        var result = new StringBuilder(Math.Min(value.Length, maxLength));
        foreach (char ch in value)
        {
            if (result.Length >= maxLength) break;
            // Escape controls, record delimiters and invisible formatting in log fields.
            var category = char.GetUnicodeCategory(ch);
            result.Append(char.IsControl(ch) || ch == ';' || category == UnicodeCategory.Format
                || category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator
                ? '_' : ch);
        }
        return result.ToString();
    }
}
