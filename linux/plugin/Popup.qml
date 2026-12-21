import QtQuick
import Quickshell
import Quickshell.Wayland
import qs.Commons
import qs.Commons as Theme

PanelWindow {
    id: popup
    signal chosen(string action)
    property alias actions: button.actions
    property alias engine: button.engine
    property alias linkCount: button.linkCount
    property alias confirming: button.confirming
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
    // Reserve tooltip space before mapping. Resizing on hover can move the
    // input region out from under the cursor on a compact custom toolbar.
    implicitWidth: Math.max(buttonWidth, 220)
    implicitHeight: buttonHeight + tipSpace
    margins.left: Math.max(0, Math.min(localX - Math.floor((implicitWidth - buttonWidth) / 2), (screen ? screen.width : implicitWidth) - implicitWidth))
    margins.top: localY - (tipAbove ? tipSpace : 0)
    mask: Region { item: button }

    Toolbar {
        id: button
        x: popup.localX - popup.margins.left
        y: popup.localY - popup.margins.top
        onChosen: action => popup.chosen(action)
        onTipChanged: {
            tooltipDelay.stop()
            tip.visible = false
            if (button.tip && popup.visible) tooltipDelay.restart()
        }
    }
    Timer {
        id: tooltipDelay
        interval: 350
        onTriggered: tip.visible = true
    }
    FontMetrics {
        id: tipFont
        font.family: Style.font.family
        font.pixelSize: Style.font.body
    }
    Rectangle {
        id: tip
        visible: false
        y: popup.tipAbove ? 0 : popup.buttonHeight + 4
        anchors.horizontalCenter: parent.horizontalCenter
        width: Math.min(Math.ceil(label.implicitWidth) + 14, 220)
        height: Math.ceil(tipFont.height) + 6
        radius: 5
        color: Theme.Color.popups.background
        border.color: Theme.Color.popups.border
        Text {
            id: label
            anchors.centerIn: parent
            width: parent.width - 14
            horizontalAlignment: Text.AlignHCenter
            elide: Text.ElideRight
            text: button.tip
            textFormat: Text.PlainText
            font.family: Style.font.family
            font.pixelSize: Style.font.body
            color: Theme.Color.popups.text
        }
    }
    onVisibleChanged: {
        tooltipDelay.stop()
        tip.visible = false
        if (!visible) button.tip = ""
    }
}
