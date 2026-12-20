import QtQuick
import Quickshell
import Quickshell.Wayland
import qs.Commons
import qs.Commons as Theme

PanelWindow {
    id: popup
    signal chosen()
    visible: false
    color: "transparent"
    exclusionMode: ExclusionMode.Ignore
    WlrLayershell.namespace: "hoverpop"
    WlrLayershell.layer: WlrLayer.Overlay
    WlrLayershell.keyboardFocus: WlrKeyboardFocus.None
    anchors { top: true; left: true }
    property int localX: 0
    property int localY: 0
    readonly property int buttonWidth: button.implicitWidth
    readonly property int buttonHeight: button.implicitHeight
    readonly property int tipSpace: tip.height + 4
    readonly property bool tipAbove: localY >= tipSpace
    implicitWidth: Math.max(buttonWidth, tip.width)
    implicitHeight: buttonHeight + tipSpace
    margins.left: Math.max(0, Math.min(localX - Math.floor((implicitWidth - buttonWidth) / 2), (screen ? screen.width : implicitWidth) - implicitWidth))
    margins.top: localY - (tipAbove ? tipSpace : 0)
    mask: Region { item: button }

    Translations { id: strings; directory: Qt.resolvedUrl("i18n") }
    CopyButton {
        id: button
        x: popup.localX - popup.margins.left
        y: popup.localY - popup.margins.top
        label: strings.t("copy")
        onChosen: popup.chosen()
    }
    Timer {
        id: tooltipDelay
        interval: 350
        running: popup.visible && button.hovered
        onTriggered: tip.visible = true
    }
    Rectangle {
        id: tip
        visible: false
        y: popup.tipAbove ? 0 : popup.buttonHeight + 4
        anchors.horizontalCenter: parent.horizontalCenter
        width: Math.min(label.implicitWidth + 14, 220)
        height: label.implicitHeight + 6
        radius: 5
        color: Theme.Color.popups.background
        border.color: Theme.Color.popups.border
        Text {
            id: label
            anchors.centerIn: parent
            text: button.label
            textFormat: Text.PlainText
            font.family: Style.font.family
            font.pixelSize: Style.font.body
            color: Theme.Color.popups.text
        }
    }
    Connections {
        target: button
        function onHoveredChanged() { tip.visible = false }
    }
    onVisibleChanged: tip.visible = false
}
