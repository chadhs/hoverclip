import SwiftUI
import UniformTypeIdentifiers

@MainActor
final class SettingsWindow: NSWindow {
    init(preferences: Preferences) {
        super.init(contentRect: NSRect(x: 0, y: 0, width: 480, height: 560),
                   styleMask: [.titled, .closable, .miniaturizable, .resizable],
                   backing: .buffered, defer: false)
        title = "HoverPop Settings"
        isReleasedWhenClosed = false
        contentView = NSHostingView(rootView: SettingsView(preferences: preferences))
        contentMinSize = NSSize(width: 440, height: 360)
        center()
    }

    func show() {
        NSApp.activate(ignoringOtherApps: true)
        makeKeyAndOrderFront(nil)
    }

    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        // The menu bar app has no Edit menu to route text-field shortcuts.
        if event.modifierFlags.intersection(.deviceIndependentFlagsMask) == .command {
            let key = event.charactersIgnoringModifiers
            if key == "w" {
                performClose(nil)
                return true
            }
            if let editor = firstResponder as? NSTextView {
                switch key {
                case "a": editor.selectAll(nil)
                case "c": editor.copy(nil)
                case "v": editor.paste(nil)
                case "x": editor.cut(nil)
                default: return super.performKeyEquivalent(with: event)
                }
                return true
            }
        }
        return super.performKeyEquivalent(with: event)
    }
}

@MainActor
private struct SettingsView: View {
    @ObservedObject var preferences: Preferences
    @State private var invalidApp = false

    var body: some View {
        Form {
            Section("Toolbar") {
                Picker("Appearance", selection: $preferences.theme) {
                    ForEach(ToolbarAppearance.allCases, id: \.self) { Text($0.rawValue) }
                }.pickerStyle(.segmented)
                Picker("Search engine", selection: $preferences.engine) {
                    ForEach(SearchEngine.allCases, id: \.self) { Text($0.rawValue) }
                }
                if preferences.engine == .custom {
                    TextField("Search URL", text: $preferences.customURL,
                              prompt: Text(verbatim: "https://example.com/search?q=***"))
                    Text("Use an HTTPS URL with *** in the path or query. Search stays hidden until the URL is valid.")
                        .font(.caption)
                        .foregroundStyle(preferences.engine.template(preferences.customURL) == nil
                                         ? Color.orange : Color.secondary)
                }
            }

            Section("Actions") {
                ForEach(preferences.order, id: \.self) { action in
                    let label = action.label(engine: preferences.engine, linkCount: 1)
                    HStack {
                        Toggle(label, isOn: Binding(
                            get: { !preferences.disabled.contains(action) },
                            set: { enabled in
                                if enabled { preferences.disabled.remove(action) }
                                else { preferences.disabled.insert(action) }
                            }
                        )).toggleStyle(.checkbox)
                        Spacer()
                        moveButton(action, label, up: true)
                        moveButton(action, label, up: false)
                    }
                }
            }

            Section {
                ForEach(preferences.excluded.sorted(), id: \.self) { id in
                    HStack {
                        if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) {
                            Image(nsImage: NSWorkspace.shared.icon(forFile: url.path))
                                .resizable().frame(width: 22, height: 22)
                            Text(url.deletingPathExtension().lastPathComponent).lineLimit(1)
                        }
                        Text(id).font(.caption).foregroundStyle(.secondary).lineLimit(1)
                        Spacer()
                        Button { preferences.excluded.remove(id) } label: {
                            Image(systemName: "minus.circle")
                        }.buttonStyle(.borderless).help("Remove \(id)").accessibilityLabel("Remove \(id)")
                    }
                }
                Button("Add Applications…", action: chooseApps)
            } header: {
                Text("Excluded apps")
            } footer: {
                Text("HoverPop skips selection detection in these apps.")
            }
        }
        .formStyle(.grouped)
        .alert("Couldn’t identify an application", isPresented: $invalidApp) {
            Button("OK") {}
        } message: {
            Text("Choose an app with a bundle identifier.")
        }
    }

    private func moveButton(_ action: Action, _ label: String, up: Bool) -> some View {
        let hint = "Move \(label) \(up ? "up" : "down")"
        return Button { preferences.move(action, by: up ? -1 : 1) } label: {
            Image(systemName: up ? "chevron.up" : "chevron.down").frame(width: 20, height: 18)
        }
        .buttonStyle(.borderless)
        .disabled(action == (up ? preferences.order.first : preferences.order.last))
        .help(hint).accessibilityLabel(hint)
    }

    private func chooseApps() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.applicationBundle]
        panel.directoryURL = URL(fileURLWithPath: "/Applications")
        panel.allowsMultipleSelection = true
        panel.prompt = "Exclude"
        guard panel.runModal() == .OK else { return }
        for url in panel.urls {
            if let id = Bundle(url: url)?.bundleIdentifier, !id.isEmpty {
                preferences.excluded.insert(id)
            } else {
                invalidApp = true
            }
        }
    }
}
