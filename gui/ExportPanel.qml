import QtQuick
import QtQuick.Layouts
import Quickshell.Io

Wizard {
    id: root
    required property var shell

    property string styleName: ""
    property string result: ""
    property bool addOptional: false
    property var queue: []
    property var items: []
    property var skipped: ({})

    readonly property var style: {
        const list = shell.info.styles || []
        for (let i = 0; i < list.length; i++) {
            if (list[i].name === styleName)
                return list[i]
        }
        return null
    }

    readonly property var dependencies: style ? (style.dependencies || []) : []
    readonly property var leftOut: items.filter(i => skipped[i.name] === true)
    readonly property string folder: folderBox.text.trim() === "" ? "~/Downloads" : folderBox.text.trim()

    title: styleName
    steps: ["Folder", "Programs", "Contents", "Extra details", "Review", "Done"]
    nextLabel: step === 4 ? "Export" : "Next"
    finished: step === 5
    canBack: step > 0 && step < 5

    onOpenChanged: {
        if (!open)
            return
        styleName = shell.selected
        result = ""
        error = ""
        busy = false
        step = 0
        addOptional = false
        queue = []
        items = []
        skipped = ({})
        lister.command = [shell.bin, "export", styleName, "--list", "--json"]
        lister.running = true
        notesBox.text = style ? (style.exportNotes || "") : ""
        folderBox.text = "~/Downloads"
        depBox.text = ""
    }

    onBack: {
        error = ""
        step--
    }

    onNext: {
        error = ""
        if (step === 3) {
            busy = true
            notesRunner.command = [shell.bin, "notes", styleName, notesBox.text.trim()]
            notesRunner.running = true
        } else if (step === 4)
            doExport()
        else
            step++
    }

    function lastLine(text) {
        const lines = text.split(/[\r\n]+/).map(s => s.trim()).filter(s => s !== "")
        return lines.length ? lines[lines.length - 1].replace("✗", "").replace("✓", "").trim() : "Something went wrong."
    }

    function editDeps(args) {
        queue = queue.concat([args])
        nextDep()
    }

    function nextDep() {
        if (busy || queue.length === 0)
            return
        const args = queue[0]
        queue = queue.slice(1)
        error = ""
        busy = true
        depsRunner.command = [shell.bin, "deps", styleName].concat(args)
        depsRunner.running = true
    }

    function setSkipped(name, value) {
        const next = Object.assign({}, skipped)
        next[name] = value
        skipped = next
    }

    function browse() {
        if (picker.item) {
            shell.hideForPicker()
            picker.item.choose(true)
        } else
            error = "There's no folder picker here, so type the path instead."
    }

    function addDep() {
        const name = depBox.text.trim()
        if (name === "")
            return
        editDeps(["add", name].concat(addOptional ? ["--optional"] : []))
        depBox.text = ""
    }

    function doExport() {
        busy = true
        const left = leftOut.map(i => i.name).join(",")
        exporter.command = [shell.bin, "export", styleName, folder, "--yes"].concat(left === "" ? [] : ["--exclude", left])
        exporter.running = true
    }

    Process {
        id: depsRunner
        stdout: StdioCollector {
            onStreamFinished: {
                root.busy = false
                if (text.includes("Missing") || text.includes("does not exist") || text.includes("doesn't"))
                    root.error = root.lastLine(text)
                root.shell.reload()
                root.nextDep()
            }
        }
    }

    Process {
        id: exporter
        stdout: StdioCollector {
            onStreamFinished: {
                root.busy = false
                if (text.includes("✓ Exported")) {
                    root.result = root.lastLine(text)
                    root.step = 5
                } else
                    root.error = root.lastLine(text)
            }
        }
    }

    Process {
        id: notesRunner
        stdout: StdioCollector {
            onStreamFinished: {
                root.busy = false
                if (text.includes("Extra details can be"))
                    root.error = root.lastLine(text)
                else {
                    root.shell.reload()
                    root.step = 4
                }
            }
        }
    }

    Process {
        id: lister
        stdout: StdioCollector {
            onStreamFinished: {
                try {
                    root.items = JSON.parse(text).sort((a, b) => a.name.toLowerCase().localeCompare(b.name.toLowerCase()))
                } catch (e) {
                    root.items = []
                }
            }
        }
    }

    Loader {
        id: picker
        source: "Picker.qml"
    }

    Connections {
        target: picker.item
        ignoreUnknownSignals: true
        function onPicked(path) {
            root.shell.show()
            folderBox.text = path
        }

        function onCancelled() { root.shell.show() }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 0
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Choose the folder to save the .rice file in."
        }

        RowLayout {
            Layout.fillWidth: true
            spacing: 6

            Input {
                id: folderBox
                Layout.fillWidth: true
                hint: "~/Downloads"
                onAccepted: root.next()
            }

            Btn {
                label: "Browse"
                onClicked: root.browse()
            }
        }

        Item { Layout.fillHeight: true }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 1
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "List the programs this style depends on, like kitty or waybar. People importing it will see this list. Mark a program optional if the style still works without it."
        }

        Flickable {
            Layout.fillWidth: true
            Layout.fillHeight: true
            clip: true
            contentWidth: width
            contentHeight: list.implicitHeight
            boundsBehavior: Flickable.StopAtBounds

            ColumnLayout {
                id: list
                width: parent.width - 14
                spacing: 6

                Muted {
                    visible: root.dependencies.length === 0
                    text: "None listed."
                }

                Repeater {
                    model: root.dependencies

                    delegate: RowLayout {
                        id: row
                        required property var modelData
                        Layout.fillWidth: true
                        spacing: 8

                        Text {
                            Layout.fillWidth: true
                            text: row.modelData.name
                            color: "#e0e0e8"
                            font.pixelSize: 13
                            elide: Text.ElideRight
                        }

                        Muted { text: "Optional" }

                        Toggle {
                            checked: row.modelData.optional
                            enabled: !root.busy
                            onToggled: value => root.editDeps(["add", row.modelData.name].concat(value ? ["--optional"] : []))
                        }

                        Btn {
                            label: "Remove"
                            enabled: !root.busy
                            onClicked: root.editDeps(["remove", row.modelData.name])
                        }
                    }
                }

                RowLayout {
                    Layout.fillWidth: true
                    Layout.topMargin: 4
                    spacing: 8

                    Input {
                        id: depBox
                        Layout.fillWidth: true
                        hint: "Program name, like kitty"
                        onAccepted: root.addDep()
                    }

                    Muted { text: "Optional" }

                    Toggle {
                        checked: root.addOptional
                        onToggled: value => root.addOptional = value
                    }

                    Btn {
                        label: "Add"
                        enabled: depBox.text.trim() !== "" && !root.busy
                        onClicked: root.addDep()
                    }
                }
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 2
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Everything below goes into the file. Turn off anything you want to keep out."
        }

        Flickable {
            Layout.fillWidth: true
            Layout.fillHeight: true
            clip: true
            contentWidth: width
            contentHeight: itemList.implicitHeight
            boundsBehavior: Flickable.StopAtBounds

            ColumnLayout {
                id: itemList
                width: parent.width - 14
                spacing: 0

                Muted {
                    visible: root.items.length === 0
                    text: "Nothing to export."
                }

                Repeater {
                    model: root.items

                    delegate: ColumnLayout {
                        id: item
                        required property var modelData
                        required property int index
                        readonly property bool off: root.skipped[modelData.name] === true
                        Layout.fillWidth: true
                        spacing: 0

                        Rectangle {
                            Layout.fillWidth: true
                            height: 1
                            color: "#2a2a32"
                            visible: item.index > 0
                        }

                        RowLayout {
                            Layout.fillWidth: true
                            Layout.topMargin: 8
                            Layout.bottomMargin: 8
                            spacing: 10

                            Toggle {
                                checked: !item.off
                                onToggled: value => root.setSkipped(item.modelData.name, !value)
                            }

                            Text {
                                Layout.fillWidth: true
                                text: item.modelData.name
                                color: item.off ? "#6c6c78" : "#e0e0e8"
                                font.pixelSize: 13
                                elide: Text.ElideRight
                            }

                            Muted {
                                Layout.preferredWidth: 70
                                text: item.modelData.kind
                            }

                            Muted {
                                Layout.preferredWidth: 64
                                horizontalAlignment: Text.AlignRight
                                text: root.sizeText(item.modelData.bytes)
                            }
                        }
                    }
                }
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 3
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Optional. Anything the person importing should know or do, like adding quickshell to startup. They see it before they import."
        }

        Rectangle {
            Layout.fillWidth: true
            Layout.fillHeight: true
            radius: 4
            color: "#1b1b20"
            border.width: 1
            border.color: notesBox.activeFocus ? "#7aa2f7" : "#2e2e36"

            TextEdit {
                id: notesBox
                anchors.fill: parent
                anchors.margins: 8
                color: "#e0e0e8"
                font.pixelSize: 13
                wrapMode: TextEdit.Wrap
                selectByMouse: true
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 4
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "An existing file with the same name in that folder will be overwritten."
        }

        Text {
            Layout.fillWidth: true
            text: "Style: " + root.styleName
            color: "#d4d4dc"
            font.pixelSize: 13
            elide: Text.ElideRight
        }

        Text {
            Layout.fillWidth: true
            text: "Folder: " + root.folder
            color: "#d4d4dc"
            font.pixelSize: 13
            elide: Text.ElideMiddle
        }

        Text {
            Layout.fillWidth: true
            visible: root.leftOut.length > 0
            text: "Leaving out: " + root.leftOut.map(i => i.name).join(", ")
            color: "#e5c07b"
            font.pixelSize: 13
            wrapMode: Text.WordWrap
        }

        Text {
            Layout.fillWidth: true
            text: root.dependencies.length === 0
                ? "Programs: none"
                : "Programs: " + root.dependencies.map(d => d.name + (d.optional ? " (optional)" : "")).join(", ")
            color: "#d4d4dc"
            font.pixelSize: 13
            wrapMode: Text.WordWrap
        }

        Item { Layout.fillHeight: true }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 5
        spacing: 10

        Text {
            Layout.fillWidth: true
            text: root.result
            color: "#d4d4dc"
            font.pixelSize: 13
            wrapMode: Text.WrapAnywhere
        }

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Double-clicking the file imports it."
        }

        Item { Layout.fillHeight: true }
    }
}
