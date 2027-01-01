using System.Text.RegularExpressions;

namespace Content.Shared._Stories.Callsign;

public static class CallsignHelper
{
    private static readonly Regex SingleQuotedCallsignRegex = new(@"(?<=^|\s)'([^'\s][^']*)'(?=\s|$)", RegexOptions.Compiled);
    private static readonly Regex DoubleQuotedCallsignRegex = new("\"([^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex ParenthesizedCallsignRegex = new(@"\(([^)]+)\)", RegexOptions.Compiled);
    private static readonly Regex MultiSpaceRegex = new(@"\s{2,}", RegexOptions.Compiled);

    public static string NormalizeName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return rawName;

        var result = rawName
            .Replace("''", "\"")
            .Replace('«', '"')
            .Replace('»', '"')
            .Replace('„', '"')
            .Replace('“', '"')
            .Replace('”', '"');

        result = SingleQuotedCallsignRegex.Replace(result, "\"$1\"");
        result = MultiSpaceRegex.Replace(result, " ").Trim();
        return result;
    }

    public static (string CleanName, string? Callsign) SplitNameAndCallsign(string rawName)
    {
        var normalized = NormalizeName(rawName);
        var match = DoubleQuotedCallsignRegex.Match(normalized);
        var regex = DoubleQuotedCallsignRegex;

        if (!match.Success)
        {
            match = ParenthesizedCallsignRegex.Match(normalized);
            regex = ParenthesizedCallsignRegex;
        }

        if (!match.Success)
            return (normalized, null);

        var callsign = match.Groups[1].Value.Trim();
        if (string.IsNullOrEmpty(callsign))
            return (normalized, null);

        var cleanName = regex.Replace(normalized, string.Empty);
        cleanName = MultiSpaceRegex.Replace(cleanName, " ").Trim();
        return (cleanName, callsign);
    }

    public static string FormatIdCardName(string cleanName, string callsign)
    {
        var spaceIdx = cleanName.IndexOf(' ');
        if (spaceIdx > 0)
            return $"{cleanName[..spaceIdx]} \"{callsign}\" {cleanName[(spaceIdx + 1)..]}";

        return $"{cleanName} \"{callsign}\"";
    }
}
