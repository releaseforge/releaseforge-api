namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>
/// Conversion between the stored comma separated address columns and the list the mail
/// client needs. Addresses are split on commas and semicolons so both hand-written
/// configuration and the stored form work.
/// </summary>
public static class EmailAddressList
{
    private static readonly char[] Separators = [',', ';'];

    public static string Join(IEnumerable<string> addresses) =>
        string.Join(", ", addresses
            .Select(address => address.Trim())
            .Where(address => address.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase));

    public static IReadOnlyList<string> Split(string? addresses) =>
        string.IsNullOrWhiteSpace(addresses)
            ? []
            : addresses
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
}
