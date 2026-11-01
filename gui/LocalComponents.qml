import QtQuick
import QtQuick.Layouts

ColumnLayout {
    id: root
    required property var shell

    readonly property var items: shell.shownStyle ? (shell.shownStyle.perStyleComponents || []) : []
    readonly property var globals: (shell.info.componentConfigs || []).map(c => c.name)
    readonly property string own: "Own files"

    Layout.preferredWidth: 0
    visible: items.length > 0
    spacing: 8

    Muted {
        Layout.topMargin: 8
        text: "Per-style components (" + root.items.length + ")"
    }

    Muted {
        Layout.fillWidth: true
        wrapMode: Text.WordWrap
        text: "This style runs only these components. To use your own setup for one, pick one of your global components. It runs in its place, with the files that came with the style."
    }

    Repeater {
        model: root.items

        delegate: ColumnLayout {
            id: row
            required property var modelData
            Layout.fillWidth: true
            spacing: 4

            Text {
                Layout.fillWidth: true
                text: row.modelData.name
                color: "#e0e0e8"
                font.pixelSize: 13
                elide: Text.ElideRight
            }

            Text {
                Layout.fillWidth: true
                text: row.modelData.source
                color: "#7c7c88"
                font.pixelSize: 11
                elide: Text.ElideMiddle
            }

            Dropdown {
                Layout.fillWidth: true
                plain: true
                options: [root.own].concat(root.globals)
                current: row.modelData.replacedBy !== "" ? row.modelData.replacedBy : root.own
                onPicked: value => root.shell.run(["replacecomponent", root.shell.selected, row.modelData.name, value === root.own ? "none" : value])
            }
        }
    }
}
