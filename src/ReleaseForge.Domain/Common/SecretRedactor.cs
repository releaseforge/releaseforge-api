using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ReleaseForge.Domain.Common;

/// <summary>
/// Masks credentials in free-form log text. Shared by ingestion (where a deployment log is
/// stored) and the assistant/triage snapshots so a secret cannot enter the database through
/// a log in the first place.
/// </summary>
public static class SecretRedactor
{
    private static readonly (Regex Pattern, string Replacement)[] Redactions =
    [
        // PEM private key blocks first: they span lines and would otherwise leak the body.
        (new Regex(
            @"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----",
            RegexOptions.Compiled | RegexOptions.CultureInvariant), "***"),
        // Known provider token prefixes.
        (new Regex(
            @"\b(?:ghp_[A-Za-z0-9]{16,}|github_pat_[A-Za-z0-9_]{16,}|AKIA[0-9A-Z]{16})\b",
            RegexOptions.Compiled | RegexOptions.CultureInvariant), "***"),
        // JWTs before the generic token rule.
        (new Regex(@"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+", RegexOptions.Compiled), "***"),
        (new Regex(@"(?i)\bbearer\s+[A-Za-z0-9._~+/=-]+", RegexOptions.Compiled), "Bearer ***"),
        (new Regex(
            @"(?i)\b(authorization\s*:\s*basic\s+)[A-Za-z0-9._~+/=-]+",
            RegexOptions.Compiled), "$1***"),
        // Credentials embedded in connection URLs such as postgres://user:pass@host.
        (new Regex(@"(?i)\b([a-z][a-z0-9+.-]*://[^/\s:@]+):[^@\s/]+@", RegexOptions.Compiled), "$1:***@"),
        // Azure Storage account keys and SAS signatures in query strings/connection strings.
        (new Regex(@"(?i)\b(accountkey|sig)=[^&\s;""']+", RegexOptions.Compiled), "$1=***"),
        // OAuth client secrets, including JSON-shaped assignments.
        (new Regex(
            @"(?i)\bclient_secret\b\s*[""']?\s*[:=]\s*[""']?[^""'\s&,;}]+",
            RegexOptions.Compiled), "client_secret=***"),
        (new Regex(@"(?i)\b(password|pwd)\s*=\s*[^;\s]+", RegexOptions.Compiled), "$1=***"),
        (new Regex(@"(?i)\bapi[_-]?key\s*[:=]\s*\S+", RegexOptions.Compiled), "api_key=***"),
        (new Regex(
            @"(?i)\b([A-Za-z0-9_]*(?:secret|token)[A-Za-z0-9_]*)\s*[:=]\s*[^&\s;,""']+",
            RegexOptions.Compiled), "$1=***")
    ];

    public static string Redact(string line)
    {
        foreach (var (pattern, replacement) in Redactions)
            line = pattern.Replace(line, replacement);

        return line;
    }

    public static string RedactText(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? string.Empty;

        return Redact(text);
    }

    /// <summary>
    /// Redacts every string value inside a JSON document while keeping the JSON valid.
    /// Used for stored structured triage output whose payload column is jsonb.
    /// </summary>
    public static string RedactJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return json ?? string.Empty;

        try
        {
            var node = JsonNode.Parse(json);
            if (node is null || !RedactNode(node))
                return json;

            return node.ToJsonString();
        }
        catch (JsonException)
        {
            // Not valid JSON: leave the payload unchanged rather than risk corrupting it.
            return json;
        }
    }

    private static bool RedactNode(JsonNode node)
    {
        var changed = false;

        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToList())
            {
                var child = obj[key];
                if (child is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    var redacted = Redact(text);
                    if (!string.Equals(text, redacted, StringComparison.Ordinal))
                    {
                        obj[key] = redacted;
                        changed = true;
                    }
                }
                else if (child is not null && RedactNode(child))
                {
                    changed = true;
                }
            }
        }
        else if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++)
            {
                var child = array[index];
                if (child is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    var redacted = Redact(text);
                    if (!string.Equals(text, redacted, StringComparison.Ordinal))
                    {
                        array[index] = redacted;
                        changed = true;
                    }
                }
                else if (child is not null && RedactNode(child))
                {
                    changed = true;
                }
            }
        }

        return changed;
    }
}
