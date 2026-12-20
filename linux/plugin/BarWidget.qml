import QtQuick
import qs.Commons
import qs.Ui

BarWidget {
    id: root
    moduleName: "io.github.chadhs.hoverpop"
    implicitWidth: button.implicitWidth
    implicitHeight: button.implicitHeight
    readonly property var service: bar && bar.shell && typeof bar.shell.serviceFor === "function"
                                   ? bar.shell.serviceFor(moduleName) : null
    // Omarchy binds lock state on the shared PluginBarApi for this plugin.
    function attach() {
        if (service && bar) service.hostBar = bar
    }
    onServiceChanged: attach()
    onBarChanged: attach()
    Component.onCompleted: attach()
    readonly property bool paused: !!service && service.paused
    readonly property bool stopped: !!service && service.stopped
    property bool popupOpen: false
    function close() { popupOpen = false }

    Translations { id: strings; directory: Qt.resolvedUrl("i18n") }

    WidgetButton {
        id: button
        anchors.fill: parent
        bar: root.bar
        text: root.stopped ? "󰓛" : root.paused ? "󰏤" : "󰆏"
        dimmed: root.paused || root.stopped
        tooltipText: root.stopped ? strings.t("stopped") : root.paused ? strings.t("paused") : "HoverPop"
        onPressed: if (root.service && !root.stopped) root.popupOpen = !root.popupOpen
    }

    PopupCard {
        id: menu
        anchorItem: root
        owner: root
        bar: root.bar
        open: root.popupOpen
        contentWidth: fittedContentWidth(Math.max(toggle.contentWidth, quitRow.contentWidth))
        contentHeight: fittedContentHeight(rows.implicitHeight)
        Column {
            id: rows
            width: parent.width
            PopupMenuRow {
                id: toggle
                text: root.paused ? strings.t("resume") : strings.t("pause")
                onTriggered: {
                    root.close()
                    if (root.service) root.service.paused = !root.paused
                }
            }
            PopupMenuRow {
                id: quitRow
                text: strings.t("quit")
                onTriggered: {
                    root.close()
                    if (root.service) root.service.quit()
                }
            }
        }
    }
}
