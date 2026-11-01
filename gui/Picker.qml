import QtQuick
import QtQuick.Dialogs

Item {
    id: root
    signal picked(string path)
    signal cancelled()

    function choose(folder) {
        if (folder)
            folderDialog.open()
        else
            fileDialog.open()
    }

    function toPath(url) {
        return decodeURIComponent(url.toString().replace(/^file:\/\//, ""))
    }

    FileDialog {
        id: fileDialog
        title: "Choose a .rice file"
        nameFilters: ["Rice files (*.rice)", "All files (*)"]
        onAccepted: root.picked(root.toPath(selectedFile))
        onRejected: root.cancelled()
    }

    FolderDialog {
        id: folderDialog
        title: "Choose a folder"
        onAccepted: root.picked(root.toPath(selectedFolder))
        onRejected: root.cancelled()
    }
}
