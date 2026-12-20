import QtQuick
import qs.Commons
import qs.Commons as Theme

Rectangle {
    id: button
    signal chosen()
    property string label: ""
    readonly property bool hovered: mouse.containsMouse
    implicitWidth: 42
    implicitHeight: 30
    radius: 9
    color: Theme.Color.popups.background
    border.color: Theme.Color.popups.border
    Accessible.role: Accessible.Button
    Accessible.name: label
    Rectangle {
        anchors.fill: parent
        anchors.margins: 3
        radius: 6
        color: mouse.pressed ? Theme.Color.accent : mouse.containsMouse ? Style.hoverFill : "transparent"
        Text {
            anchors.centerIn: parent
            textFormat: Text.PlainText
            text: "󰆏"
            font.family: Style.font.family
            font.pixelSize: 18
            color: mouse.pressed ? Theme.Color.background : Theme.Color.popups.text
        }
    }
    MouseArea {
        id: mouse
        anchors.fill: parent
        hoverEnabled: true
        cursorShape: Qt.PointingHandCursor
        onClicked: button.chosen()
    }
}
