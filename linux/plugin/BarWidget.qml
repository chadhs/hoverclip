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
        if (service && bar) {
            service.hostBar = bar
            if (!service.settingsAnchor) service.settingsAnchor = root
            if (root.settings && typeof root.settings === "object") {
                service.widgetSettings = root.settings
            }
        }
    }
    onServiceChanged: attach()
    onBarChanged: attach()
    onSettingsChanged: attach()
    Component.onCompleted: attach()
    readonly property bool paused: !!service && service.paused
    readonly property bool stopped: !!service && service.stopped
    readonly property bool disableInFullscreen: !service || service.disableInFullscreen
    readonly property string activeApp: service ? service.activeAppClass : ""
    readonly property string activeExclusion: service ? service.activeExclusionMatch : ""
    readonly property bool activeExcluded: activeExclusion.length > 0
    readonly property string appTarget: activeExcluded ? activeExclusion : activeApp
    readonly property string displayApp: appTarget.length > 28 ? appTarget.slice(0, 27) + "…" : appTarget
    property bool popupOpen: false
    function close() { popupOpen = false }

    function plainTooltip(text) {
        return String(text || "").replace(/[<>&]/g, "")
    }

    Translations { id: strings; directory: Qt.resolvedUrl("i18n") }

    WidgetButton {
        id: button
        anchors.fill: parent
        bar: root.bar
        text: root.stopped ? "󰓛" : root.paused ? "󰏤" : "󰆏"
        dimmed: root.paused || root.stopped || root.activeExcluded
        tooltipText: root.stopped
            ? strings.t("stopped")
            : root.paused
                ? strings.t("paused")
                : root.activeExcluded && root.displayApp
                    ? root.plainTooltip(strings.t("disabled_in_app_tooltip").arg(root.displayApp))
                    : "HoverPop"
        onPressed: {
            if (root.service && !root.stopped) {
                if (!root.popupOpen && !root.activeApp) root.service.seedActiveWindow()
                root.popupOpen = !root.popupOpen
            }
        }
    }

    PopupCard {
        id: menu
        anchorItem: root
        owner: root
        bar: root.bar
        open: root.popupOpen
        contentWidth: fittedContentWidth(Math.max(
            toggle.contentWidth,
            appRow.visible ? appRow.contentWidth : 0,
            fullscreenRow.contentWidth,
            settingsRow.contentWidth,
            quitRow.contentWidth))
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
                id: appRow
                visible: root.displayApp.length > 0
                text: strings.t("disable_in_app").arg(root.displayApp)
                checked: root.activeExcluded
                onTriggered: {
                    root.close()
                    if (root.service) root.service.toggleCurrentAppExcluded()
                }
            }
            PopupMenuRow {
                id: fullscreenRow
                text: strings.t("disable_fullscreen")
                checked: root.disableInFullscreen
                onTriggered: {
                    root.close()
                    if (root.service) root.service.setDisableInFullscreen(!root.disableInFullscreen)
                }
            }
            PopupMenuRow {
                id: settingsRow
                text: strings.t("settings")
                onTriggered: {
                    root.close()
                    if (!root.service || !root.bar || !root.bar.shell) return
                    root.service.settingsAnchor = root
                    root.bar.shell.summon(root.moduleName, "")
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
