using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HoverPop.Core;

// Port of macos/Sources/HoverPop/WebActions.swift. Both apps share macos/Tests/HoverPopTests/links.json.
public static partial class WebActions
{
    public const string GoogleSearchTemplate = "https://www.google.com/search?q=***";

    // Opening more links than this asks for confirmation first.
    public const int LinkConfirmationThreshold = 5;

    public static bool ValidTemplate(string template)
    {
        int marker = template.IndexOf("***", StringComparison.Ordinal);
        if (marker < 0 || marker != template.LastIndexOf("***", StringComparison.Ordinal) ||
            !template.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(template, UriKind.Absolute, out Uri? uri) || !uri.IsWellFormedOriginalString())
        {
            return false;
        }

        int end = template.IndexOfAny(['/', '?', '#'], "https://".Length);
        return end >= 0 && !template[..end].Contains('@') && uri.Host.Length > 0 &&
            uri.PathAndQuery.Contains("***", StringComparison.Ordinal);
    }

    public static string? Search(string selection, string template = GoogleSearchTemplate)
    {
        string text = selection.Trim();
        if (text.Length == 0 || !ValidTemplate(template))
        {
            return null;
        }

        string url = template.Replace("***", PercentEncode(text, IsAsciiAlphanumeric), StringComparison.Ordinal);
        return IsWebUrl(url) ? url : null;
    }

    public static IReadOnlyList<string> Links(string selection)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (string word in SplitOnWhitespace(selection))
        {
            string? url = WebUrl(TrimPunctuation(word));
            if (url is not null && seen.Add(url))
            {
                result.Add(url);
            }
        }

        return result;
    }

    public static bool RequiresConfirmation(int linkCount) => linkCount > LinkConfirmationThreshold;

    // The launcher hands these strings to the shell, so accept only absolute HTTP and HTTPS addresses.
    public static bool IsWebUrl(string candidate) =>
        Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        !string.IsNullOrEmpty(uri.Host) &&
        string.IsNullOrEmpty(uri.UserInfo) &&
        (candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
         candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> SplitOnWhitespace(string text)
    {
        int start = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (start >= 0)
                {
                    yield return text[start..i];
                    start = -1;
                }
            }
            else if (start < 0)
            {
                start = i;
            }
        }

        if (start >= 0)
        {
            yield return text[start..];
        }
    }

    private static string TrimPunctuation(string word)
    {
        const string leadingWrappers = "(\"'[{<\u201C\u2018";
        int begin = 0;
        while (begin < word.Length && leadingWrappers.Contains(word[begin]))
        {
            begin++;
        }

        // A straight apostrophe is legal in a URL. Strip it only for a matching wrapper.
        int outerQuotes = 0;
        for (int i = 0; i < begin; i++)
        {
            if (word[i] == '\'')
            {
                outerQuotes++;
            }
        }

        // Count unmatched closers once. Balanced parentheses in article names and
        // brackets in IPv6 addresses stay.
        int extraParens = 0;
        int extraBrackets = 0;
        for (int i = begin; i < word.Length; i++)
        {
            switch (word[i])
            {
                case '(': extraParens--; break;
                case ')': extraParens++; break;
                case '[': extraBrackets--; break;
                case ']': extraBrackets++; break;
            }
        }

        int end = word.Length;
        while (end > begin)
        {
            char last = word[end - 1];
            if (last == ')' && extraParens > 0)
            {
                extraParens--;
            }
            else if (last == ']' && extraBrackets > 0)
            {
                extraBrackets--;
            }
            else if (last == '\'' && outerQuotes > 0)
            {
                outerQuotes--;
            }
            else if (".,;:!?\"}>\u201D\u2019".IndexOf(last) < 0)
            {
                return word[begin..end];
            }

            end--;
        }

        return string.Empty;
    }

    // Match the whole word so an email address or another URI scheme can't become a link.
    [GeneratedRegex(
        """\A(https?://)?(\[[a-f0-9:.]+\]|[a-z0-9.\-]+)(?::([0-9]{1,5}))?([/?#][^<>"\\]*)?\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WebAddress();

    [GeneratedRegex("%(?![0-9A-Fa-f]{2})")]
    private static partial Regex StrayPercent();

    private static string? WebUrl(string token)
    {
        if (token.Length == 0 || token.Any(char.IsControl))
        {
            return null;
        }

        Match match = WebAddress().Match(token);
        if (!match.Success)
        {
            return null;
        }

        bool isExplicit = match.Groups[1].Success;
        string host = match.Groups[2].Value;
        if (host.Length > 253 || !host.All(char.IsAscii))
        {
            return null;
        }

        if (match.Groups[3].Success &&
            (!int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) ||
             port is < 1 or > 65535))
        {
            return null;
        }

        if (isExplicit && host.StartsWith('['))
        {
            if (!IsIPv6(host[1..^1]))
            {
                return null;
            }
        }
        else if (isExplicit && host.All(c => char.IsAsciiDigit(c) || c == '.'))
        {
            if (!IsIPv4(host))
            {
                return null;
            }
        }
        else
        {
            string[] labels = host.Split('.');
            if (!labels.All(l => l.Length is >= 1 and <= 63 && l[0] != '-' && l[^1] != '-'))
            {
                return null;
            }

            if (!isExplicit || labels.Length > 1)
            {
                string tld = labels[^1];
                if (labels.Length < 2 || tld.Length < 2 || !tld.All(char.IsAsciiLetter))
                {
                    return null;
                }
            }
        }

        // Encode only the suffix, leaving the authority (including IPv6 brackets) intact.
        // The first # starts the fragment. Later # characters are fragment data.
        int start = match.Groups[4].Success ? match.Groups[4].Index : token.Length;
        string suffix = token[start..];
        int hash = suffix.IndexOf('#');
        string[] parts = hash < 0 ? [suffix] : [suffix[..hash], suffix[(hash + 1)..]];
        var encoded = parts.Select(part => StrayPercent().Replace(PercentEncode(part, IsUrlQueryAllowed), "%25"));

        string url = (isExplicit ? string.Empty : "https://") + token[..start] + string.Join('#', encoded);
        return IsWebUrl(url) ? url : null;
    }

    private static bool IsIPv4(string host)
    {
        string[] octets = host.Split('.');
        return octets.Length == 4 && octets.All(o =>
            o.Length is >= 1 and <= 3 &&
            (o.Length == 1 || o[0] != '0') &&
            int.Parse(o, CultureInfo.InvariantCulture) <= 255);
    }

    private static bool IsIPv6(string address) =>
        address.Length > 0 &&
        System.Net.IPAddress.TryParse(address, out System.Net.IPAddress? ip) &&
        ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;

    private static bool IsAsciiAlphanumeric(char c) => char.IsAsciiLetterOrDigit(c);

    // Foundation's CharacterSet.urlQueryAllowed plus '%', matching the macOS encoder.
    private static bool IsUrlQueryAllowed(char c) =>
        char.IsAsciiLetterOrDigit(c) || "!$&'()*+,-./:;=?@_~%".Contains(c);

    private static string PercentEncode(string text, Func<char, bool> allowed)
    {
        var builder = new StringBuilder(text.Length);
        Span<byte> utf8 = stackalloc byte[4];
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.IsAscii && allowed((char)rune.Value))
            {
                builder.Append((char)rune.Value);
                continue;
            }

            int count = rune.EncodeToUtf8(utf8);
            for (int i = 0; i < count; i++)
            {
                builder.Append('%').Append(utf8[i].ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }
}
