import Darwin
import Foundation

enum WebActions {
    static func search(_ selection: String) -> URL? {
        let text = selection.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty,
              let query = text.addingPercentEncoding(withAllowedCharacters: .alphanumerics)
        else { return nil }
        return URL(string: "https://www.google.com/search?q=" + query)
    }

    static func firstLink(in selection: String) -> URL? {
        for word in selection.split(whereSeparator: \.isWhitespace) {
            if let url = webURL(trimPunctuation(word)) { return url }
        }
        return nil
    }

    private static func trimPunctuation(_ word: Substring) -> String {
        var token = word.drop(while: { "(\"'[{<“‘".contains($0) })
        // A straight apostrophe is legal in a URL. Strip it only for a matching wrapper.
        var outerQuotes = word[..<token.startIndex].filter { $0 == "'" }.count
        // Count unmatched closers once so nested wrappers are cheap to remove.
        // Balanced parentheses in article names and brackets in IPv6 addresses stay.
        var extraParens = 0
        var extraBrackets = 0
        for c in token {
            switch c {
            case "(": extraParens -= 1
            case ")": extraParens += 1
            case "[": extraBrackets -= 1
            case "]": extraBrackets += 1
            default: break
            }
        }
        while let last = token.last {
            switch last {
            case ")" where extraParens > 0: extraParens -= 1
            case "]" where extraBrackets > 0: extraBrackets -= 1
            case "'" where outerQuotes > 0: outerQuotes -= 1
            case ".", ",", ";", ":", "!", "?", "\"", "}", ">", "”", "’": break
            default: return String(token)
            }
            token.removeLast()
        }
        return ""
    }

    // Match the whole word so an email address or another URI scheme can't become a link.
    private static let webAddress = #/(?i)(https?://)?(\[[a-f0-9:.]+\]|[a-z0-9.\-]+)(?::([0-9]{1,5}))?([/?#][^<>"\\]*)?/#

    private static func webURL(_ token: String) -> URL? {
        guard let match = token.wholeMatch(of: webAddress),
              token.rangeOfCharacter(from: .controlCharacters) == nil else { return nil }
        let explicit = match.1 != nil
        let host = match.2
        guard host.count <= 253, host.allSatisfy(\.isASCII) else { return nil }
        if let port = match.3, !(1...65535).contains(Int(port) ?? 0) { return nil }
        if explicit && host.first == "[" {
            var ip = in6_addr()
            guard inet_pton(AF_INET6, String(host.dropFirst().dropLast()), &ip) == 1 else { return nil }
        } else if explicit && host.allSatisfy({ $0.isNumber || $0 == "." }) {
            var ip = in_addr()
            guard inet_pton(AF_INET, String(host), &ip) == 1 else { return nil }
        } else {
            let labels = host.split(separator: ".", omittingEmptySubsequences: false)
            guard labels.allSatisfy({ (1...63).contains($0.count) && $0.first != "-" && $0.last != "-" })
            else { return nil }
            if !explicit || labels.count > 1 {
                guard labels.count > 1, let tld = labels.last, tld.count >= 2,
                      tld.allSatisfy(\.isLetter) else { return nil }
            }
        }

        // Encode only the suffix, leaving the authority (including IPv6 brackets) intact.
        // The first # starts the fragment. Subsequent # characters are fragment data.
        let start = match.4?.startIndex ?? token.endIndex
        let allowed = CharacterSet.urlQueryAllowed.union(CharacterSet(charactersIn: "%"))
        var parts = [String]()
        for part in token[start...].split(separator: "#", maxSplits: 1, omittingEmptySubsequences: false) {
            guard let encoded = part.addingPercentEncoding(withAllowedCharacters: allowed) else { return nil }
            // A stray % can cause URL(string:) to double-encode valid escapes on macOS 14+.
            parts.append(encoded.replacing(#/%(?![0-9A-Fa-f]{2})/#, with: "%25"))
        }
        let prefix = explicit ? "" : "https://"
        return URL(string: prefix + token[..<start] + parts.joined(separator: "#"))
    }
}
