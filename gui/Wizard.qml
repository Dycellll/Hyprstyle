import QtQuick
import QtQuick.Layouts

Item {
    id: root
    property bool open: false
    property string title: ""
    property var steps: []
    property int step: 0
    property bool canNext: true
    property bool canBack: true
    property string nextLabel: "Next"
    property bool busy: false
    property bool finished: false
    property string error: ""
    default property alias content: slot.data
    function sizeText(bytes) {
        const units = ["B", "KB", "MB", "GB", "TB"]
        let value = bytes
        let unit = 0
        while (value >= 1024 && unit < units.length - 1) {
            value /= 1024
            unit++
        }
        return unit === 0 ? bytes + " B" : value.toFixed(1).replace(/\.0$/, "") + " " + units[unit]
    }

    signal closed()
    signal back()
    signal next()

    opacity: open ? 1 : 0
    visible: opacity > 0

    Behavior on opacity { NumberAnimation { duration: 180; easing.type: Easing.OutCubic } }

    Rectangle {
        anchors.fill: parent
        radius: 6
        color: "#cc101014"

        MouseArea {
            anchors.fill: parent
            onClicked: root.closed()
        }
    }

    Rectangle {
        anchors.left: parent.left
        anchors.right: parent.right
        anchors.bottom: parent.bottom
        anchors.margins: 12
        anchors.bottomMargin: root.open ? 12 : -24
        height: Math.min(parent.height - 24, 560)
        radius: 4
        color: "#1b1b20"
        border.width: 1
        border.color: "#2a2a30"

        Behavior on anchors.bottomMargin { NumberAnimation { duration: 240; easing.type: Easing.OutCubic } }

        MouseArea {
            anchors.fill: parent
        }

        ColumnLayout {
            anchors.fill: parent
            anchors.margins: 16
            spacing: 10

            RowLayout {
                Layout.fillWidth: true
                spacing: 8

                Text {
                    text: root.steps[root.step] || ""
                    color: "#e6e6ee"
                    font.pixelSize: 16
                }

                Muted {
                    Layout.fillWidth: true
                    text: root.title
                    elide: Text.ElideRight
                }

                Muted { text: (root.step + 1) + " of " + root.steps.length }
            }

            Rectangle {
                Layout.fillWidth: true
                height: 2
                color: "#2a2a32"

                Rectangle {
                    height: parent.height
                    width: parent.width * (root.step + 1) / root.steps.length
                    color: "#7aa2f7"

                    Behavior on width { NumberAnimation { duration: 180; easing.type: Easing.OutCubic } }
                }
            }

            Item {
                id: slot
                Layout.fillWidth: true
                Layout.fillHeight: true
                Layout.topMargin: 4
            }

            Text {
                Layout.fillWidth: true
                visible: root.error !== ""
                text: root.error
                color: "#e06c75"
                font.pixelSize: 12
                wrapMode: Text.WordWrap
            }

            RowLayout {
                Layout.fillWidth: true
                spacing: 8

                Muted {
                    Layout.fillWidth: true
                    text: root.busy ? "Working..." : ""
                }

                Btn {
                    visible: !root.finished
                    label: "Cancel"
                    onClicked: root.closed()
                }

                Btn {
                    visible: !root.finished && root.step > 0
                    label: "Back"
                    enabled: root.canBack && !root.busy
                    onClicked: root.back()
                }

                Btn {
                    label: root.finished ? "Close" : root.nextLabel
                    accent: true
                    enabled: root.finished || (root.canNext && !root.busy)
                    onClicked: root.finished ? root.closed() : root.next()
                }
            }
        }
    }
}
