import QtQuick

Rectangle {
    id: root
    property var options: []
    property string current: ""
    property bool open: false
    property bool plain: false
    property bool searchable: options.length > 7
    property int maxRows: 7
    property string query: ""
    property int hot: 0
    property real anchorX: 0
    property real anchorY: 0
    property bool flipUp: false
    signal picked(string value)

    readonly property int rowHeight: 28
    readonly property int searchHeight: 34
    readonly property var shown: filtered(options, query)
    readonly property bool over: head.containsMouse || popupHover.hovered || search.activeFocus

    function capital(word) {
        return word.charAt(0).toUpperCase() + word.slice(1)
    }

    function label(value) {
        if (plain)
            return value

        const parts = value.split("-")
        return parts.length > 1 ? capital(parts[0]) + " (" + capital(parts[1]) + ")" : capital(value)
    }

    function filtered(list, text) {
        const needle = text.trim().toLowerCase()

        if (needle === "")
            return list

        return list.filter(v => v.toLowerCase().indexOf(needle) >= 0 || label(v).toLowerCase().indexOf(needle) >= 0)
    }

    function topItem() {
        let item = root

        while (item.parent)
            item = item.parent

        return item
    }

    function popupHeightFor(count) {
        return 4 + (searchable ? searchHeight : 0) + Math.min(Math.max(count, 1), maxRows) * rowHeight
    }

    function place() {
        const top = topItem()
        const point = root.mapToItem(top, 0, 0)
        const full = popupHeightFor(options.length)

        anchorX = point.x
        anchorY = point.y
        flipUp = point.y + height + 4 + full > top.height - 8 && point.y - full - 4 > 8
    }

    function choose(value) {
        open = false
        picked(value)
    }

    function move(step) {
        if (shown.length === 0)
            return

        hot = Math.max(0, Math.min(shown.length - 1, hot + step))
        list.positionViewAtIndex(hot, ListView.Contain)
    }

    onOpenChanged: {
        if (open) {
            query = ""
            hot = Math.max(0, options.indexOf(current))
            place()

            if (searchable)
                Qt.callLater(() => search.forceActiveFocus())
        } else {
            search.focus = false
        }
    }

    onQueryChanged: hot = 0

    onOverChanged: {
        if (over)
            closer.stop()
        else if (open)
            closer.restart()
    }

    implicitWidth: 140
    implicitHeight: 30
    radius: 4
    color: "#1b1b20"
    opacity: enabled ? 1 : 0.4
    border.width: 1
    border.color: open || head.containsMouse ? "#7aa2f7" : "#2e2e36"

    Behavior on border.color { ColorAnimation { duration: 140 } }
    Behavior on opacity { NumberAnimation { duration: 140 } }

    Timer {
        id: closer
        interval: 350
        onTriggered: root.open = false
    }

    Text {
        anchors.left: parent.left
        anchors.leftMargin: 10
        anchors.right: arrow.left
        anchors.rightMargin: 6
        anchors.verticalCenter: parent.verticalCenter
        text: root.label(root.current)
        color: "#d4d4dc"
        font.pixelSize: 13
        elide: Text.ElideRight
    }

    Text {
        id: arrow
        anchors.right: parent.right
        anchors.rightMargin: 10
        anchors.verticalCenter: parent.verticalCenter
        text: "▾"
        color: "#a8a8b2"
        font.pixelSize: 12
        rotation: root.open ? 180 : 0

        Behavior on rotation { NumberAnimation { duration: 160; easing.type: Easing.OutCubic } }
    }

    MouseArea {
        id: head
        anchors.fill: parent
        hoverEnabled: true
        cursorShape: Qt.PointingHandCursor
        onClicked: root.open = !root.open
    }

    Rectangle {
        id: popup
        parent: root.topItem()
        z: 1000
        x: root.anchorX
        y: root.flipUp ? root.anchorY - 4 - height : root.anchorY + root.height + 4
        width: root.width
        height: root.popupHeightFor(root.shown.length)
        radius: 4
        color: "#1b1b20"
        border.width: 1
        border.color: "#34343c"
        opacity: root.open ? 1 : 0
        visible: opacity > 0

        Behavior on opacity { NumberAnimation { duration: 140 } }

        HoverHandler { id: popupHover }

        WheelHandler {
            acceptedDevices: PointerDevice.Mouse | PointerDevice.TouchPad
            onWheel: event => {
                const room = list.contentHeight - list.height

                if (room > 0)
                    list.contentY = Math.max(0, Math.min(room, list.contentY - event.angleDelta.y / 120 * root.rowHeight * 2))
            }
        }

        Rectangle {
            visible: root.searchable
            x: 4
            y: 4
            width: parent.width - 8
            height: root.searchHeight - 8
            radius: 3
            color: "#14141a"
            border.width: 1
            border.color: search.activeFocus ? "#7aa2f7" : "#2e2e36"

            TextInput {
                id: search
                anchors.fill: parent
                anchors.leftMargin: 8
                anchors.rightMargin: 8
                verticalAlignment: TextInput.AlignVCenter
                color: "#d4d4dc"
                selectionColor: "#7aa2f7"
                selectedTextColor: "#14141a"
                font.pixelSize: 12
                clip: true
                text: root.query
                onTextEdited: root.query = text
                onAccepted: {
                    if (root.shown.length > 0)
                        root.choose(root.shown[Math.min(root.hot, root.shown.length - 1)])
                }
                Keys.onUpPressed: root.move(-1)
                Keys.onDownPressed: root.move(1)
                Keys.onEscapePressed: root.open = false
                Keys.onShortcutOverride: event => {
                    if (event.key === Qt.Key_Escape)
                        event.accepted = true
                }
            }

            Text {
                anchors.fill: search
                verticalAlignment: Text.AlignVCenter
                text: "Search..."
                color: "#62626c"
                font.pixelSize: 12
                opacity: search.text === "" ? 1 : 0
            }
        }

        ListView {
            id: list
            x: 2
            y: 2 + (root.searchable ? root.searchHeight : 0)
            width: parent.width - 4
            height: Math.min(Math.max(root.shown.length, 1), root.maxRows) * root.rowHeight
            clip: true
            model: root.shown
            boundsBehavior: Flickable.StopAtBounds
            interactive: false

            delegate: Rectangle {
                id: row
                required property string modelData
                required property int index
                width: list.width
                height: root.rowHeight
                radius: 3
                color: rowHit.containsMouse || (root.searchable && index === root.hot) ? "#2a2a31" : "transparent"

                Behavior on color { ColorAnimation { duration: 120 } }

                Text {
                    anchors.left: parent.left
                    anchors.leftMargin: 8
                    anchors.right: parent.right
                    anchors.rightMargin: 8
                    anchors.verticalCenter: parent.verticalCenter
                    text: root.label(row.modelData)
                    color: row.modelData === root.current ? "#7aa2f7" : "#d4d4dc"
                    font.pixelSize: 13
                    elide: Text.ElideRight
                }

                MouseArea {
                    id: rowHit
                    anchors.fill: parent
                    hoverEnabled: true
                    cursorShape: Qt.PointingHandCursor
                    onClicked: root.choose(row.modelData)
                }
            }
        }

        Rectangle {
            visible: list.contentHeight > list.height
            x: popup.width - 6
            width: 3
            radius: 1.5
            color: "#4a4a55"
            y: list.y + list.visibleArea.yPosition * list.height
            height: Math.max(16, list.visibleArea.heightRatio * list.height)
        }

        Text {
            visible: root.shown.length === 0
            x: 10
            y: 2 + (root.searchable ? root.searchHeight : 0) + (root.rowHeight - height) / 2
            text: "No matches"
            color: "#7c7c88"
            font.pixelSize: 12
        }
    }
}
