import QtQuick
import QtQuick.Layouts
import Quickshell.Io

Wizard {
    id: root
    required property var shell
    signal imported(string name)

    property var info: null
    property string checkedPath: ""
    property bool replaceOn: false
    property var marks: ({})
    property var off: ({})
    property var uses: ({})
    property bool done: false

    readonly property string finalName: nameBox.text.trim()
    readonly property bool replacing: (shell.info.styles || []).some(s => s.name === finalName)
    readonly property string notes: info ? (info.notes || "") : ""
    readonly property var deps: info ? info.dependencies : []
    readonly property var unresolved: deps.filter(d => !d.found && !d.optional && marks[d.name] !== true)
    readonly property var components: info ? info.components : []
    readonly property var scripts: info ? (info.scripts || []) : []
    readonly property var globals: (shell.info.componentConfigs || []).map(c => c.name)
    readonly property string own: "Own files"
    readonly property var kept: components.filter(c => off[c.name] !== true)
    readonly property var swapped: kept.filter(c => (uses[c.name] || "") !== "")
    readonly property bool hasHooks: kept.some(c => (uses[c.name] || "") === "" && (c.loadHook !== "" || c.saveHook !== ""))
        || (scripts.length > 0 && kept.length > 0)

    title: root.info ? root.info.name : ""
    steps: ["File", "Details", "Components", "Review", "Done"]
    nextLabel: step === 3 ? "Import" : "Next"
    finished: step === 4
    canBack: step > 0 && step < 4
    canNext: step === 0 ? pathBox.text.trim() !== ""
        : step === 1 ? finalName !== "" && unresolved.length === 0
        : step === 3 ? (!replacing || replaceOn)
        : true

    onOpenChanged: {
        if (!open)
            return
        info = null
        checkedPath = ""
        error = ""
        busy = false
        step = 0
        replaceOn = false
        marks = ({})
        off = ({})
        uses = ({})
        pathBox.text = ""
        nameBox.text = ""
        pathBox.focusInput()
    }

    onBack: {
        error = ""
        step--
    }

    onNext: {
        error = ""
        if (step === 0) {
            if (info !== null && checkedPath === pathBox.text.trim())
                step = 1
            else
                check(false)
        } else if (step === 3)
            doImport()
        else
            step++
    }

    function browse() {
        if (picker.item) {
            shell.hideForPicker()
            picker.item.choose(false)
        } else
            error = "There's no file picker here, so type the path instead."
    }

    function prefill(path) {
        pathBox.text = path
        check(false)
    }

    function size(bytes) {
        const units = ["B", "KB", "MB", "GB", "TB"]
        let value = bytes
        let unit = 0
        while (value >= 1024 && unit < units.length - 1) {
            value /= 1024
            unit++
        }
        return unit === 0 ? bytes + " B" : value.toFixed(1).replace(/\.0$/, "") + " " + units[unit]
    }

    function outside(source) {
        const home = shell.info.home || ""
        if (source === "" || source.startsWith("~") || home === "")
            return false
        return source !== home && !source.startsWith(home + "/")
    }

    function lastLine(text) {
        const lines = text.split(/[\r\n]+/).map(s => s.trim()).filter(s => s !== "")
        return lines.length ? lines[lines.length - 1].replace("✗", "").trim() : "Something went wrong."
    }

    function setMark(name, value) {
        const next = Object.assign({}, marks)
        next[name] = value
        marks = next
    }

    function setOff(name, value) {
        const next = Object.assign({}, off)
        next[name] = value
        off = next
    }

    function setUse(name, value) {
        const next = Object.assign({}, uses)
        next[name] = value === own ? "" : value
        uses = next
    }

    function check(again) {
        const path = pathBox.text.trim()
        if (path === "" || busy)
            return
        error = ""
        busy = true
        recheck = again
        checker.command = [shell.bin, "inspect", path, "--json"]
        checker.running = true
    }

    property bool recheck: false

    function doImport() {
        const args = [shell.bin, "import", pathBox.text.trim(), "--yes"]
        if (finalName !== info.name)
            args.push("--name", finalName)
        if (replacing)
            args.push("--replace")
        if (deps.some(d => !d.found && !d.optional))
            args.push("--ignore-deps")
        const skipped = components.filter(c => off[c.name] === true).map(c => c.name)
        if (skipped.length > 0)
            args.push("--skip", skipped.join(","))
        const pairs = swapped.map(c => c.name + "=" + uses[c.name])
        if (pairs.length > 0)
            args.push("--use", pairs.join(","))
        busy = true
        importer.command = args
        importer.running = true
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
            pathBox.text = path
            root.check(false)
        }

        function onCancelled() { root.shell.show() }
    }

    Process {
        id: checker
        stdout: StdioCollector {
            onStreamFinished: {
                root.busy = false
                try {
                    const data = JSON.parse(text)
                    root.info = data
                    root.checkedPath = pathBox.text.trim()
                    if (!root.recheck) {
                        nameBox.text = data.name
                        root.replaceOn = false
                        root.marks = ({})
                        root.off = ({})
                        root.uses = ({})
                        root.step = 1
                    }
                } catch (e) {
                    root.error = root.lastLine(text)
                }
            }
        }
    }

    Process {
        id: importer
        stdout: StdioCollector {
            onStreamFinished: {
                root.busy = false
                if (text.includes("✓ Imported")) {
                    root.imported(root.finalName)
                    root.step = 4
                } else
                    root.error = root.lastLine(text)
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 0
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Choose a .rice file. Nothing is added until the last step."
        }

        RowLayout {
            Layout.fillWidth: true
            spacing: 6

            Input {
                id: pathBox
                Layout.fillWidth: true
                hint: "~/Downloads/black.rice"
                onAccepted: root.next()
            }

            Btn {
                label: "Browse"
                enabled: !root.busy
                onClicked: root.browse()
            }
        }

        Item { Layout.fillHeight: true }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 1
        spacing: 8

        Muted { text: "Name" }

        Input {
            id: nameBox
            Layout.fillWidth: true
            hint: "Rice name"
        }

        Text {
            Layout.fillWidth: true
            visible: root.replacing
            text: "A rice named '" + root.finalName + "' already exists. Pick another name, or overwrite it on the review step."
            color: "#e5c07b"
            font.pixelSize: 12
            wrapMode: Text.WordWrap
        }

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: root.info && root.info.description !== "" ? root.info.description : "No description."
        }

        Muted { text: root.info ? "Size: " + root.size(root.info.sizeBytes) : "" }

        RowLayout {
            Layout.fillWidth: true
            Layout.topMargin: 6
            spacing: 8

            Muted {
                Layout.fillWidth: true
                text: root.deps.length === 0 ? "No dependencies." : "Dependencies"
            }

            Btn {
                visible: root.deps.some(d => !d.found)
                label: "Recheck"
                enabled: !root.busy
                onClicked: root.check(true)
            }
        }

        Flickable {
            Layout.fillWidth: true
            Layout.fillHeight: true
            clip: true
            contentWidth: width
            contentHeight: depList.implicitHeight
            boundsBehavior: Flickable.StopAtBounds

            ColumnLayout {
                id: depList
                width: parent.width - 14
                spacing: 6

                Repeater {
                    model: root.deps

                    delegate: RowLayout {
                        id: dep
                        required property var modelData
                        readonly property bool marked: root.marks[modelData.name] === true
                        Layout.fillWidth: true
                        spacing: 8

                        Text {
                            Layout.fillWidth: true
                            text: dep.modelData.name + (dep.modelData.optional ? "  (optional)" : "")
                            color: "#e0e0e8"
                            font.pixelSize: 13
                            elide: Text.ElideRight
                        }

                        Text {
                            visible: dep.modelData.found || dep.marked
                            text: dep.modelData.found ? "Found" : "Marked as done"
                            color: "#98c379"
                            font.pixelSize: 12
                        }

                        Text {
                            visible: !dep.modelData.found && !dep.marked
                            text: dep.modelData.optional ? "Not found" : "Missing"
                            color: dep.modelData.optional ? "#e5c07b" : "#e06c75"
                            font.pixelSize: 12
                        }

                        Muted {
                            visible: !dep.modelData.found
                            text: "Mark as done"
                        }

                        Toggle {
                            visible: !dep.modelData.found
                            checked: dep.marked
                            onToggled: value => root.setMark(dep.modelData.name, value)
                        }
                    }
                }

                Text {
                    Layout.fillWidth: true
                    visible: root.unresolved.length > 0
                    text: "Missing: " + root.unresolved.map(d => d.name).join(", ") + ". Install them and recheck, or mark them as done if they aren't programs (a font, for example)."
                    color: "#e06c75"
                    font.pixelSize: 12
                    wrapMode: Text.WordWrap
                }
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 2
        spacing: 8

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: root.components.length === 0
                ? "This rice has no components."
                : "Turn off any component you don't want, or run one of your global components in its place."
        }

        Flickable {
            Layout.fillWidth: true
            Layout.fillHeight: true
            clip: true
            contentWidth: width
            contentHeight: compList.implicitHeight
            boundsBehavior: Flickable.StopAtBounds

            ColumnLayout {
                id: compList
                width: parent.width - 14
                spacing: 12

                Repeater {
                    model: root.components

                    delegate: ColumnLayout {
                        id: comp
                        required property var modelData
                        readonly property bool skipped: root.off[modelData.name] === true
                        readonly property string swap: root.uses[modelData.name] || ""
                        Layout.fillWidth: true
                        spacing: 4

                        RowLayout {
                            Layout.fillWidth: true
                            spacing: 10

                            Toggle {
                                checked: !comp.skipped
                                onToggled: value => root.setOff(comp.modelData.name, !value)
                            }

                            Text {
                                text: comp.modelData.name
                                color: comp.skipped ? "#6c6c78" : "#e0e0e8"
                                font.pixelSize: 13
                            }

                            Text {
                                Layout.fillWidth: true
                                text: comp.modelData.source
                                color: "#7c7c88"
                                font.pixelSize: 11
                                elide: Text.ElideMiddle
                            }
                        }

                        Text {
                            Layout.fillWidth: true
                            visible: comp.skipped
                            text: "Turning this off may break the style."
                            color: "#e5c07b"
                            font.pixelSize: 12
                            wrapMode: Text.WordWrap
                        }

                        Text {
                            Layout.fillWidth: true
                            visible: !comp.skipped && root.outside(comp.modelData.source)
                            text: "Its source is outside your home folder."
                            color: "#e5c07b"
                            font.pixelSize: 12
                        }

                        Dropdown {
                            Layout.fillWidth: true
                            visible: !comp.skipped && root.globals.length > 0
                            plain: true
                            options: [root.own].concat(root.globals)
                            current: comp.swap !== "" ? comp.swap : root.own
                            onPicked: value => root.setUse(comp.modelData.name, value)
                        }

                        Text {
                            Layout.fillWidth: true
                            visible: !comp.skipped && comp.swap === "" && comp.modelData.loadHook !== ""
                            text: "runs on load: " + comp.modelData.loadHook
                            color: "#8a8a94"
                            font.family: "monospace"
                            font.pixelSize: 11
                            wrapMode: Text.WrapAnywhere
                        }

                        Text {
                            Layout.fillWidth: true
                            visible: !comp.skipped && comp.swap === "" && comp.modelData.saveHook !== ""
                            text: "runs on save: " + comp.modelData.saveHook
                            color: "#8a8a94"
                            font.family: "monospace"
                            font.pixelSize: 11
                            wrapMode: Text.WrapAnywhere
                        }
                    }
                }

                Muted {
                    Layout.fillWidth: true
                    Layout.topMargin: 4
                    visible: root.scripts.length > 0
                    wrapMode: Text.WordWrap
                    text: "Includes " + root.scripts.length + " script" + (root.scripts.length === 1 ? "" : "s") + " that the hooks use."
                }
            }
        }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 3
        spacing: 8

        Text {
            Layout.fillWidth: true
            text: "Name: " + root.finalName
            color: "#d4d4dc"
            font.pixelSize: 13
            elide: Text.ElideRight
        }

        Text {
            Layout.fillWidth: true
            text: "Components: " + root.kept.length + " of " + root.components.length + " will be added"
                + (root.swapped.length > 0 ? ", " + root.swapped.length + " using a global component" : "")
            color: "#d4d4dc"
            font.pixelSize: 13
            wrapMode: Text.WordWrap
        }

        Text {
            Layout.fillWidth: true
            visible: root.components.length > root.kept.length
            text: "Turned off: " + root.components.filter(c => root.off[c.name] === true).map(c => c.name).join(", ")
            color: "#e5c07b"
            font.pixelSize: 12
            wrapMode: Text.WordWrap
        }

        RowLayout {
            Layout.fillWidth: true
            Layout.topMargin: 6
            visible: root.replacing
            spacing: 8

            Toggle {
                checked: root.replaceOn
                onToggled: value => root.replaceOn = value
            }

            Text {
                Layout.fillWidth: true
                text: "Overwrite the existing '" + root.finalName + "'"
                color: "#e5c07b"
                font.pixelSize: 12
                wrapMode: Text.WordWrap
            }
        }

        Muted {
            Layout.topMargin: 6
            visible: root.notes !== ""
            text: "Extra details"
        }

        Text {
            Layout.fillWidth: true
            visible: root.notes !== ""
            text: root.notes
            color: "#d4d4dc"
            font.pixelSize: 13
            wrapMode: Text.WordWrap
        }

        Text {
            Layout.fillWidth: true
            Layout.topMargin: 6
            visible: root.hasHooks
            text: "Hooks run shell commands on your machine. Only import rices you trust."
            color: "#e5c07b"
            font.pixelSize: 12
            wrapMode: Text.WordWrap
        }

        Item { Layout.fillHeight: true }
    }

    ColumnLayout {
        anchors.fill: parent
        visible: root.step === 4
        spacing: 10

        Muted {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "'" + root.finalName + "' is now in your styles library."
        }

        Item { Layout.fillHeight: true }
    }
}
