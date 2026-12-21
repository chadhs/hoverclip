import QtQuick
import QtQuick.Layouts
import qs.Commons
import qs.Commons as Theme
import qs.Ui
import "Actions.js" as Actions
import "WebActions.js" as Web

Item {
    id: root
    property var shell: null
    property var service: null
    property bool opened: false
    property var order: []
    property var disabled: []
    property var excluded: []
    property string engine: "Google"
    property bool fullscreen: true
    property string currentClass: ""
    property string savedState: ""
    property string errorMessage: ""
    readonly property bool validSearch: !!Web.template(engine, custom.text)
    readonly property color ink: Theme.Color.popups.text
    readonly property int gap: Style.space(8)

    Translations { id: strings; directory: Qt.resolvedUrl("i18n") }

    // Compare only values edited here. The shell strips the widget id
    // and may deliver the remaining keys in a different order on reload.
    function fingerprint(config) {
        return JSON.stringify([config.actionOrder, config.disabledActions, config.searchEngine,
                               config.customSearchURL, config.excludedApps, config.disableInFullscreen])
    }

    function open(payload) {
        if (opened) return
        if (!service || !service.hostBar || service.hostBar.sessionLocked || service.stopped) {
            dismiss()
            return
        }
        if (!service.settingsAnchor && typeof service.hostBar.moduleWidgets === "function") {
            const widgets = service.hostBar.moduleWidgets(service.pluginId)
            if (widgets && widgets.length) service.settingsAnchor = widgets[0]
        }
        if (!service.settingsAnchor) { dismiss(); return }
        service.dismiss()
        const saved = service.settings
        savedState = fingerprint(saved)
        entry.clear()
        view.contentY = 0
        order = Actions.order(saved.actionOrder)
        disabled = Actions.ids(saved.disabledActions)
        engine = Web.engineName(saved.searchEngine)
        provider.value = engine
        custom.text = String(saved.customSearchURL || "")
        excluded = service.parseExclusions(service.excludedApps)
        fullscreen = service.disableInFullscreen
        currentClass = service.activeAppClass
        errorMessage = ""
        opened = true
    }

    function close() {
        if (!opened) return
        opened = false
        Qt.callLater(root.finishHide)
    }

    // Let the shell finish delivering queued summons before unloading us.
    function finishHide() {
        if (!opened && shell) shell.hide("io.github.chadhs.hoverpop")
    }

    function dismiss() {
        if (opened) close()
        else Qt.callLater(root.finishHide)
    }

    function reorder(index, delta) {
        const target = index + delta
        order = Actions.move(order, index, delta)
        Qt.callLater(function() {
            const row = actionRows.itemAt(target)
            if (opened && row) row.focusMove(delta)
        })
    }

    function reveal(item) {
        if (!opened || !item.activeFocus) return
        const y = item.mapToItem(body, 0, 0).y
        if (y < view.contentY) view.contentY = y
        else if (y + item.height > view.contentY + view.height)
            view.contentY = y + item.height - view.height
    }

    function addClass(value, fromEntry) {
        const cls = value.trim()
        if (!cls || /[,\x00-\x1f\x7f]/.test(cls) || service.utf8Hex(cls).length > 256
                || excluded.length >= 128 || service.utf8Hex(excluded.concat(cls).join(",")).length > 8192) {
            errorMessage = strings.t("invalid_class")
            return
        }
        if (!excluded.some(item => item.toLowerCase() === cls.toLowerCase()))
            excluded = excluded.concat(cls)
        errorMessage = ""
        if (fromEntry) entry.clear()
    }

    function removeClass(index) {
        excluded = excluded.filter((_, i) => i !== index)
        Qt.callLater(function() {
            if (!opened) return
            const next = rules.count ? rules.itemAt(Math.min(index, rules.count - 1)) : null
            if (next) next.focusRemove()
            else entry.forceActiveFocus()
        })
    }

    function save() {
        if (!validSearch || !service) return
        if (entry.text.trim()) {
            errorMessage = strings.t("unfinished")
            return
        }
        if (fingerprint(service.settings) !== savedState) {
            errorMessage = strings.t("conflict")
            return
        }
        const success = service.updateSettings({
            actionOrder: order.join(","),
            disabledActions: disabled.join(","),
            searchEngine: engine,
            // Built-in engines accept any draft. Validate the template
            // separately so hiding the field cannot save a rejected URL.
            customSearchURL: Web.template("Custom", custom.text)
                || Web.template("Custom", service.settings.customSearchURL),
            excludedApps: excluded.join(","),
            disableInFullscreen: fullscreen
        })
        if (success) dismiss()
        else errorMessage = strings.t("save_failed")
    }

    Connections {
        target: root.service ? root.service.hostBar : null
        function onSessionLockedChanged() {
            if (root.service && root.service.hostBar && root.service.hostBar.sessionLocked) root.close()
        }
    }

    component Caption: Text {
        textFormat: Text.PlainText
        font.family: Style.font.family
        font.pixelSize: Style.font.body
        color: root.ink
        elide: Text.ElideRight
    }
    component Section: Caption {
        font.bold: true
        Layout.topMargin: root.gap
        Layout.fillWidth: true
    }
    component Control: Button {
        focusable: true
        foreground: root.ink
        opacity: enabled ? 1 : 0.38
        Accessible.name: tooltipText || text
        property bool inBody: true
        onActiveFocusChanged: if (inBody) root.reveal(this)
    }

    KeyboardPanel {
        id: panel
        anchorItem: root.service ? root.service.settingsAnchor : null
        bar: root.service ? root.service.hostBar : null
        owner: root
        onAnchorItemChanged: if (root.opened && !anchorItem) root.close()
        open: root.opened
        focusTarget: form
        contentWidth: fittedContentWidth(Style.space(460))
        contentHeight: fittedContentHeight(layout.implicitHeight)

        FocusScope {
            id: form
            anchors.fill: parent
            Keys.onEscapePressed: root.dismiss()

            ColumnLayout {
                id: layout
                anchors.fill: parent
                spacing: root.gap

                RowLayout {
                    Caption {
                        text: strings.t("title")
                        font.pixelSize: Style.font.subtitle
                        font.bold: true
                        Layout.fillWidth: true
                    }
                    Control {
                        inBody: false
                        text: strings.t("cancel")
                        onClicked: root.dismiss()
                    }
                    Control {
                        inBody: false
                        text: strings.t("save")
                        enabled: root.validSearch
                        selected: true
                        onClicked: root.save()
                    }
                }

                Caption {
                    visible: !!root.errorMessage
                    text: root.errorMessage
                    color: Theme.Color.urgent
                    Layout.fillWidth: true
                    wrapMode: Text.WordWrap
                }
                Flickable {
                    id: view
                    clip: true
                    Layout.fillWidth: true
                    Layout.fillHeight: true
                    Layout.preferredHeight: body.implicitHeight
                    contentHeight: body.implicitHeight
                    boundsBehavior: Flickable.StopAtBounds
                    WheelScroll { flickable: view }
                    ColumnLayout {
                        id: body
                        width: view.width
                        spacing: Style.space(4)

                        Section { text: strings.t("actions") }
                        Repeater {
                            id: actionRows
                            model: root.order
                            delegate: RowLayout {
                                id: row
                                function focusMove(delta) {
                                    const arrow = delta < 0 ? up : down
                                    const target = arrow.enabled ? arrow : toggle
                                    target.forceActiveFocus()
                                    root.reveal(target)
                                }
                                required property string modelData
                                required property int index
                                readonly property string label: strings.t(modelData === "link" ? "link" : modelData === "search" ? "search_action" : modelData)
                                Layout.fillWidth: true
                                Toggle {
                                    id: toggle
                                    onActiveFocusChanged: root.reveal(this)
                                    Layout.fillWidth: true
                                    implicitHeight: Style.space(34)
                                    foreground: root.ink
                                    label: row.label
                                    titleSize: Style.font.body
                                    checked: !root.disabled.includes(row.modelData)
                                    onClicked: root.disabled = checked
                                        ? root.disabled.concat(row.modelData)
                                        : root.disabled.filter(key => key !== row.modelData)
                                }
                                Control {
                                    id: up
                                    text: "↑"
                                    tooltipText: strings.t("up").arg(row.label)
                                    enabled: row.index > 0
                                    onClicked: root.reorder(row.index, -1)
                                }
                                Control {
                                    id: down
                                    text: "↓"
                                    tooltipText: strings.t("down").arg(row.label)
                                    enabled: row.index + 1 < root.order.length
                                    onClicked: root.reorder(row.index, 1)
                                }
                            }
                        }
                        Caption {
                            visible: root.disabled.length === root.order.length
                            text: strings.t("none")
                            Layout.fillWidth: true
                        }

                        Section { text: strings.t("search_engine") }
                        FocusScope {
                            Layout.fillWidth: true
                            implicitHeight: provider.implicitHeight
                            onActiveFocusChanged: root.reveal(this)
                            Dropdown {
                                id: provider
                                anchors.fill: parent
                                showLabel: false
                                options: Web.engineNames()
                                onChanged: value => root.engine = value
                            }
                        }
                        TextField {
                            id: custom
                            foreground: root.ink
                            onActiveFocusChanged: root.reveal(this)
                            visible: root.engine === "Custom"
                            Layout.fillWidth: true
                            maximumLength: 4096
                            placeholderText: "https://example.org/search?q=***"
                            Accessible.name: strings.t("custom_url")
                        }
                        Caption {
                            visible: root.engine === "Custom"
                            text: strings.t("template_hint")
                            Layout.fillWidth: true
                            wrapMode: Text.WordWrap
                            color: root.validSearch ? root.ink : Theme.Color.urgent
                        }

                        Section { text: strings.t("exclusions") }
                        Toggle {
                            Layout.fillWidth: true
                            implicitHeight: Style.space(36)
                            titleSize: Style.font.body
                            foreground: root.ink
                            onActiveFocusChanged: root.reveal(this)
                            label: strings.t("disable_fullscreen")
                            checked: root.fullscreen
                            onClicked: root.fullscreen = !root.fullscreen
                        }
                        RowLayout {
                            Layout.fillWidth: true
                            Control {
                                text: strings.t("exclude_active")
                                enabled: !!root.currentClass && !!root.service
                                    && !root.service.isAppExcluded(root.currentClass, root.excluded.join(","))
                                onClicked: root.addClass(root.currentClass)
                            }
                            Caption {
                                text: root.currentClass
                                Layout.fillWidth: true
                            }
                        }
                        RowLayout {
                            Layout.fillWidth: true
                            TextField {
                                id: entry
                                // Keep one extra character so oversized input
                                // fails validation instead of saving a prefix.
                                maximumLength: 129
                                foreground: root.ink
                                onActiveFocusChanged: root.reveal(this)
                                Layout.fillWidth: true
                                placeholderText: strings.t("class_hint")
                                onAccepted: root.addClass(text, true)
                                onTextEdited: root.errorMessage = ""
                            }
                            Control {
                                text: strings.t("add")
                                enabled: !!entry.text.trim()
                                onClicked: root.addClass(entry.text, true)
                            }
                        }
                        Repeater {
                            id: rules
                            model: root.excluded
                            delegate: RowLayout {
                                id: rule
                                function focusRemove() { removeButton.forceActiveFocus() }
                                required property string modelData
                                required property int index
                                Layout.fillWidth: true
                                Caption {
                                    text: rule.modelData
                                    Layout.fillWidth: true
                                    Layout.leftMargin: root.gap
                                }
                                Control {
                                    id: removeButton
                                    text: "×"
                                    tooltipText: strings.t("remove")
                                    onClicked: root.removeClass(rule.index)
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
