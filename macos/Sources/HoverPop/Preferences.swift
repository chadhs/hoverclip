import AppKit
import Combine

enum Action: String, CaseIterable {
    case link, search, cut, copy, paste

    func label(engine: SearchEngine, linkCount: Int) -> String {
        switch self {
        case .link: return linkCount > 1 ? "Open \(linkCount) links" : "Open link"
        case .search: return engine == .custom ? "Search custom site" : "Search \(engine.rawValue)"
        case .cut: return "Cut"
        case .copy: return "Copy"
        case .paste: return "Paste"
        }
    }

    var symbol: String? {
        switch self {
        case .link: return "link"
        case .search: return "magnifyingglass"
        default: return nil
        }
    }
}

enum ToolbarAppearance: String, CaseIterable {
    case automatic = "Automatic", light = "Light", dark = "Dark"

    var appearance: NSAppearance? {
        switch self {
        case .automatic: return nil
        case .light: return NSAppearance(named: .aqua)
        case .dark: return NSAppearance(named: .darkAqua)
        }
    }
}

@MainActor
final class Preferences: ObservableObject {
    private let defaults: UserDefaults
    @Published private(set) var order: [Action] {
        didSet { defaults.set(order.map(\.rawValue), forKey: "actionOrder") }
    }
    @Published var disabled: Set<Action> {
        didSet { defaults.set(disabled.map(\.rawValue), forKey: "disabledActions") }
    }
    @Published var excluded: Set<String> {
        didSet { defaults.set(Array(excluded), forKey: "excludedApps") }
    }
    @Published var engine: SearchEngine {
        didSet { defaults.set(engine.rawValue, forKey: "searchEngine") }
    }
    @Published var customURL: String {
        didSet { defaults.set(customURL, forKey: "customSearchURL") }
    }
    @Published var theme: ToolbarAppearance {
        didSet { defaults.set(theme.rawValue, forKey: "toolbarAppearance") }
    }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        var restored = [Action]()
        for id in defaults.stringArray(forKey: "actionOrder") ?? [] {
            if let action = Action(rawValue: id), !restored.contains(action) { restored.append(action) }
        }
        order = restored + Action.allCases.filter { !restored.contains($0) }
        disabled = Set((defaults.stringArray(forKey: "disabledActions") ?? []).compactMap(Action.init))
        excluded = Set(defaults.stringArray(forKey: "excludedApps") ?? [])
        engine = SearchEngine(rawValue: defaults.string(forKey: "searchEngine") ?? "") ?? .google
        customURL = defaults.string(forKey: "customSearchURL") ?? ""
        theme = ToolbarAppearance(rawValue: defaults.string(forKey: "toolbarAppearance") ?? "") ?? .dark
    }

    func move(_ action: Action, by offset: Int) {
        guard let index = order.firstIndex(of: action), order.indices.contains(index + offset) else { return }
        order.swapAt(index, index + offset)
    }

    func allows(_ bundleID: String?) -> Bool {
        !order.allSatisfy(disabled.contains) && !(bundleID.map(excluded.contains) ?? false)
    }

    func visibleActions(linkCount: Int) -> [Action] {
        order.filter {
            guard !disabled.contains($0) else { return false }
            switch $0 {
            case .link: return linkCount > 0
            case .search: return engine.template(customURL) != nil
            default: return true
            }
        }
    }
}
