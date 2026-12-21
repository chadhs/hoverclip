import QtQuick
import qs.Commons
import qs.Commons as Theme

Rectangle {
    id: bar
    property var actions: []
    property int linkCount: 0
    property string engine: "Google"
    property bool confirming: false
    property string tip: ""
    signal chosen(string action)

    Translations { id: strings; directory: Qt.resolvedUrl("i18n") }
    FontMetrics {
        id: metrics
        font.family: Style.font.family
        font.pixelSize: Style.font.body
    }

    function item(key) {
        if (key === "link") return {key, icon:true, text:"󰌷", label:linkCount > 1 ? strings.t("links").arg(linkCount) : strings.t("link")}
        if (key === "search") return {key, icon:true, text:"󰍉", label:engine === "Custom" ? strings.t("custom_search") : strings.t("search").arg(engine)}
        const label = key === "question" ? strings.t("question").arg(linkCount) : strings.t(key)
        return {key, icon:false, text:label, label}
    }

    // Calculate sizes synchronously, before the layer and Lua hit box are armed.
    readonly property var items: (confirming ? ["question","cancel","open"] : actions).map(key => {
        const entry = item(key)
        entry.width = entry.icon ? 34 : Math.max(38, Math.ceil(metrics.advanceWidth(entry.text)) + 18)
        return entry
    })
    implicitWidth: items.reduce((sum, entry) => sum + entry.width, 8)
    implicitHeight: Math.max(30, Math.ceil(metrics.height) + 12)
    radius: 9
    color: Theme.Color.popups.background
    border.color: Theme.Color.popups.border
    onItemsChanged: tip = ""

    MouseArea {
        anchors.fill: parent
        onClicked: bar.chosen("padding")
    }
    Row {
        anchors.centerIn: parent
        Repeater {
            model: bar.items
            delegate: Rectangle {
                required property var modelData
                width: modelData.width
                height: bar.height - 6
                radius: 6
                color: mouse.pressed ? Theme.Color.accent : mouse.containsMouse ? Style.hoverFill : "transparent"
                Accessible.role: mouse.enabled ? Accessible.Button : Accessible.StaticText
                Accessible.name: modelData.label
                Text {
                    anchors.centerIn: parent
                    textFormat: Text.PlainText
                    text: modelData.text
                    font.family: Style.font.family
                    font.pixelSize: modelData.icon ? 18 : Style.font.body
                    color: mouse.pressed ? Theme.Color.background : Theme.Color.popups.text
                }
                MouseArea {
                    id: mouse
                    enabled: modelData.key !== "question"
                    anchors.fill: parent
                    hoverEnabled: true
                    cursorShape: Qt.PointingHandCursor
                    onContainsMouseChanged: {
                        if (containsMouse && !bar.confirming) bar.tip = modelData.label
                        else if (bar.tip === modelData.label) bar.tip = ""
                    }
                    // Releasing over another button does not emit clicked.
                    // Lua ignores retain when the release left the entire bar.
                    onReleased: event => {
                        if (event.x < 0 || event.y < 0 || event.x >= width || event.y >= height)
                            bar.chosen("padding")
                    }
                    onClicked: bar.chosen(modelData.key)
                }
            }
        }
    }
}
