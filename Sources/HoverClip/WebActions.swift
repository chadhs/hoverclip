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
            var token = word
            while let c = token.first, "(\"'[{<“‘".contains(c) { token.removeFirst() }
            while let c = token.last, ".,;:!?\"}>”’".contains(c) { token.removeLast() }
            // Keep balanced parentheses in article names and brackets in IPv6 addresses.
            for (opening, closing): (Character, Character) in [("(", ")"), ("[", "]")] where token.last == closing {
                var extra = token.reduce(0) { $0 + ($1 == closing ? 1 : $1 == opening ? -1 : 0) }
                while extra > 0, token.last == closing {
                    token.removeLast()
                    extra -= 1
                }
            }
            if let url = webURL(String(token)) { return url }
        }
        return nil
    }

    // Match the whole word so an email address or another URI scheme can't become a link.
    private static let webAddress = #/(?i)(https?://)?(\[[a-f0-9:.]+\]|[a-z0-9.\-]+)(?::([0-9]{1,5}))?(?:[/?#][^<>"\\]*)?/#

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
        return URL(string: explicit ? token : "https://" + token)
    }
}
