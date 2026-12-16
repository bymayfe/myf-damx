import QtQuick
import QtQuick.Controls as QQC2
import QtQuick.Layouts
import org.kde.kcmutils as KCMUtils
import org.kde.kirigami as Kirigami
import org.kde.plasma.components as PlasmaComponents
import org.kde.plasma.core as PlasmaCore
import org.kde.plasma.plasma5support as Plasma5Support
import org.kde.plasma.plasmoid

PlasmoidItem {
    id: root

    readonly property var modes: [
        { key: "low-power", name: "ECO", hint: "Battery saver", color: "#2ecc71", ac: false, battery: true },
        { key: "quiet", name: "Quiet", hint: "Lowest power", color: "#f5f5f5", ac: true, battery: false },
        { key: "balanced", name: "Balanced", hint: "Everyday", color: "#ff9800", ac: true, battery: true },
        { key: "balanced-performance", name: "Performance", hint: "Gaming", color: "#f44336", ac: true, battery: false },
        { key: "performance", name: "Turbo", hint: "Heavy load, LLM", color: "#a855f7", ac: true, battery: false }
    ]
    readonly property var visibleModes: modes.filter(m => (onAc ? m.ac : m.battery) || m.key === profile)
    readonly property var currentMode: modes.find(m => m.key === (pendingKey || profile)) ?? null

    property string profile: ""
    property bool onAc: true
    // Last parsed output of the helper script
    property var info: ({})
    // Smoothed battery current in µA, the raw reading jumps around
    property real current: 0
    property string error: ""
    property bool busy: false
    // Batteries Plasma does not know about: [{ name, type, percent, charging }]
    property var extraDevices: []
    property real devicesReadAt: 0
    // Mode picked by scrolling, shown at once but applied only when scrolling stops
    property string pendingKey: ""

    // KDE's power services, null when its private modules are unavailable
    readonly property var kde: kdeLoader.item
    readonly property bool blocked: kde?.blocked ?? false

    // Warnings shown under the battery and under the mode slider
    readonly property var batteryNotes: {
        const notes = [];
        if (onAc && discharging) {
            notes.push("The charger is too weak: the battery is draining while plugged in.");
        }
        if (kde && kde.chargeLimit > 0 && kde.chargeLimit < 100) {
            notes.push("Charging is limited to about " + kde.chargeLimit + "%.");
        }
        return notes;
    }
    readonly property var modeNotes: {
        const notes = [];
        if (error) {
            notes.push(error);
        }
        if (kde?.degradation) {
            notes.push(kde.degradation === "high-operating-temperature" ? "The computer is too hot, performance may be reduced." : "Performance may be reduced (" + kde.degradation + ").");
        }
        for (const hold of kde?.profileHolds ?? []) {
            notes.push((hold.name || "An app") + " requests " + (hold.profile === "power-saver" ? "power saver" : "performance") + " mode" + (hold.reason ? " (" + hold.reason + ")" : "") + ".");
        }
        return notes;
    }

    function describeRequest(request) {
        const sleep = request.behaviors.some(b => b === "sleep");
        const screen = request.behaviors.some(b => b === "idle");
        const what = sleep && screen ? "sleep and screen locking" : screen ? "screen locking" : "sleep";
        return (request.allowed ? (request.active ? "blocking " : "wants to block ") : "not allowed to block ") + what;
    }

    readonly property int modeIndex: visibleModes.findIndex(m => m.key === (pendingKey || profile))
    readonly property bool charging: info.state === "Charging"
    readonly property bool discharging: info.state === "Discharging"
    readonly property string batteryIcon: {
        if (info.percent == null) {
            return "battery-missing-symbolic";
        }
        const level = String(Math.round(info.percent / 10) * 10).padStart(3, "0");
        return "battery-" + level + (onAc ? "-charging" : "") + "-symbolic";
    }
    readonly property string batteryState: {
        switch (info.state) {
        case "Full": return "Full";
        case "Charging": return "Charging";
        case "Discharging": return "Discharging";
        case "Not charging": return "Plugged in, not charging";
        default: return "";
        }
    }
    readonly property string remaining: {
        if (current < 50000 || info.now == null || !(charging || discharging)) {
            return "";
        }
        const minutes = Math.round((charging ? info.full - info.now : info.now) * 60 / current);
        const h = Math.floor(minutes / 60);
        return (h > 0 ? h + " h " : "") + (minutes % 60) + " min";
    }
    readonly property string script: "sh '" + decodeURIComponent(Qt.resolvedUrl("../code/nitro-mode.sh").toString().replace(/^file:\/\//, "")).replace(/'/g, "'\\''") + "'"

    function refresh() {
        runner.connectSource(script + (expanded ? " status full" : " status"));
    }
    // Each read makes the headset's dongle switch modes for a moment, so do it rarely
    function refreshDevices() {
        if (Date.now() - devicesReadAt < 30000) {
            return;
        }
        devicesReadAt = Date.now();
        runner.connectSource(script + " devices");
    }
    function setMode(key) {
        if (busy || key === profile) {
            return;
        }
        busy = true;
        error = "";
        runner.connectSource(script + " set " + key);
    }
    // Show a mode at once, apply it when the user stops moving
    function pick(index) {
        if (index === modeIndex || !visibleModes[index]) {
            return;
        }
        pendingKey = visibleModes[index].key;
        applyTimer.restart();
    }
    // Scroll up for more power, down for less; stops at both ends
    function step(direction) {
        pick(modeIndex + direction);
    }

    Plasmoid.icon: batteryIcon
    toolTipMainText: info.percent == null ? "NitroDial" : "Battery " + info.percent + "%" + (batteryState ? " · " + batteryState : "")
    toolTipSubText: (currentMode ? "Mode: " + currentMode.name + " (" + currentMode.hint + ")" : "Could not read the mode")
        + (blocked ? "\nSleep or screen locking is blocked" : "")
        + "\nScroll: change mode · Middle-click: block sleep"
    Plasmoid.contextualActions: [
        PlasmaCore.Action {
            text: "Block Sleep and Screen Locking"
            icon.name: "system-suspend-inhibited"
            checkable: true
            checked: root.kde?.manuallyBlocked ?? false
            enabled: root.kde !== null
            onTriggered: root.kde.toggleBlock()
        },
        PlasmaCore.Action {
            text: "Show Battery Percentage on Icon"
            icon.name: "format-number-percent"
            checkable: true
            checked: Plasmoid.configuration.showPercentage
            onTriggered: Plasmoid.configuration.showPercentage = !Plasmoid.configuration.showPercentage
        },
        PlasmaCore.Action {
            text: "Show Energy Information…"
            icon.name: "documentinfo"
            onTriggered: KCMUtils.KCMLauncher.openInfoCenter("kcm_energyinfo")
        },
        PlasmaCore.Action {
            text: "Configure Power Management…"
            icon.name: "configure"
            onTriggered: KCMUtils.KCMLauncher.openSystemSettings("kcm_powerdevilprofilesconfig")
        }
    ]
    switchWidth: Kirigami.Units.gridUnit * 10
    switchHeight: Kirigami.Units.gridUnit * 10

    onExpandedChanged: {
        refresh();
        if (root.expanded) {
            refreshDevices();
        }
    }
    Component.onCompleted: {
        refresh();
        refreshDevices();
    }

    Loader {
        id: kdeLoader
        source: "KdePower.qml"
    }

    Timer {
        interval: 2000
        running: true
        repeat: true
        onTriggered: root.refresh()
    }

    Timer {
        interval: 120000
        running: true
        repeat: true
        onTriggered: root.refreshDevices()
    }

    Timer {
        id: applyTimer
        interval: 350
        onTriggered: {
            if (root.busy) {
                restart();
            } else if (root.pendingKey === root.profile) {
                root.pendingKey = "";
            } else {
                root.setMode(root.pendingKey);
            }
        }
    }

    Plasma5Support.DataSource {
        id: runner
        engine: "executable"
        onNewData: (source, data) => {
            disconnectSource(source);
            const failed = data["exit code"] !== 0;
            if (source.includes(" set ")) {
                root.busy = false;
                if (!failed) {
                    root.profile = source.split(" ").pop();
                }
                if (!applyTimer.running) {
                    root.pendingKey = "";
                }
                root.error = failed ? (data.stderr.trim() || "Could not change the mode") : "";
                root.refresh();
                return;
            }
            if (source.endsWith(" devices")) {
                try {
                    root.extraDevices = JSON.parse(data.stdout);
                } catch (e) {
                    root.extraDevices = [];
                    console.warn("NitroDial: bad device status", data.stdout);
                }
                return;
            }
            if (failed) {
                return;
            }
            try {
                const s = JSON.parse(data.stdout);
                root.profile = s.profile;
                root.onAc = s.ac === 1;
                if (s.current === null || s.state !== root.info.state) {
                    root.current = Math.abs(s.current ?? 0);
                } else {
                    root.current = root.current > 0 ? root.current * 0.8 + Math.abs(s.current) * 0.2 : Math.abs(s.current);
                }
                root.info = s;
            } catch (e) {
                console.warn("NitroDial: bad status", data.stdout);
            }
        }
    }

    component DetailRow: RowLayout {
        property string label
        property string value

        visible: value !== ""

        PlasmaComponents.Label {
            Layout.fillWidth: true
            font: Kirigami.Theme.smallFont
            opacity: 0.7
            text: parent.label
        }
        PlasmaComponents.Label {
            font: Kirigami.Theme.smallFont
            text: parent.value
        }
    }

    component DeviceRow: RowLayout {
        id: deviceRow

        property string icon
        property string name
        property int percent: -1

        width: parent?.width ?? 0
        spacing: Kirigami.Units.gridUnit

        Kirigami.Icon {
            implicitWidth: Kirigami.Units.iconSizes.medium
            implicitHeight: implicitWidth
            source: deviceRow.icon
        }
        ColumnLayout {
            Layout.fillWidth: true
            spacing: Kirigami.Units.smallSpacing

            RowLayout {
                PlasmaComponents.Label {
                    Layout.fillWidth: true
                    elide: Text.ElideRight
                    text: deviceRow.name
                }
                PlasmaComponents.Label {
                    text: (deviceRow.percent >= 0 ? deviceRow.percent : "–") + "%"
                }
            }
            PlasmaComponents.ProgressBar {
                Layout.fillWidth: true
                from: 0
                to: 100
                value: Math.max(0, deviceRow.percent)
            }
        }
    }

    compactRepresentation: MouseArea {
        hoverEnabled: true
        acceptedButtons: Qt.LeftButton | Qt.MiddleButton
        onClicked: mouse => {
            if (mouse.button === Qt.MiddleButton) {
                root.kde?.toggleBlock();
            } else {
                root.expanded = !root.expanded;
            }
        }

        property int wheelDelta: 0
        onWheel: wheel => {
            const delta = (wheel.inverted ? -1 : 1) * (wheel.angleDelta.y || -wheel.angleDelta.x);
            // Touchpads send many small deltas, a mouse wheel notch is 120
            wheelDelta += delta;
            while (Math.abs(wheelDelta) >= 120) {
                const direction = wheelDelta > 0 ? 1 : -1;
                wheelDelta -= direction * 120;
                root.step(direction);
            }
        }

        Kirigami.Icon {
            id: trayIcon
            anchors.fill: parent
            source: root.batteryIcon
            active: parent.containsMouse
        }
        // Mode colour badge on the battery icon
        Rectangle {
            readonly property real iconSize: Math.min(trayIcon.width, trayIcon.height)
            // Moves to the top when the percentage takes the bottom
            readonly property bool onTop: percentLabel.visible
            width: Math.max(6, Math.round(iconSize * 0.4))
            height: width
            radius: width / 2
            x: Math.round((trayIcon.width + iconSize) / 2 - width)
            y: Math.round(onTop ? (trayIcon.height - iconSize) / 2 : (trayIcon.height + iconSize) / 2 - height)
            color: root.currentMode ? root.currentMode.color : Kirigami.Theme.disabledTextColor
            border.width: 1
            border.color: Kirigami.Theme.backgroundColor
        }
        // Sleep block badge, top left
        Kirigami.Icon {
            readonly property real iconSize: Math.min(trayIcon.width, trayIcon.height)
            visible: root.blocked
            width: Math.max(8, Math.round(iconSize * 0.5))
            height: width
            x: Math.round((trayIcon.width - iconSize) / 2)
            y: Math.round((trayIcon.height - iconSize) / 2)
            source: "system-suspend-inhibited-symbolic"
        }
        PlasmaComponents.Label {
            id: percentLabel
            visible: Plasmoid.configuration.showPercentage && root.info.percent != null && root.info.percent < 100
            anchors.horizontalCenter: parent.horizontalCenter
            anchors.bottom: parent.bottom
            text: root.info.percent ?? ""
            font.bold: true
            font.pixelSize: Math.max(8, Math.round(Math.min(trayIcon.width, trayIcon.height) * 0.45))
            style: Text.Outline
            styleColor: Kirigami.Theme.backgroundColor
        }
    }

    // Scrolls when the tray popup is shorter than the content, e.g. with many blocking apps.
    fullRepresentation: PlasmaComponents.ScrollView {
        id: popupScroll

        Layout.minimumWidth: Kirigami.Units.gridUnit * 18
        Layout.preferredWidth: Kirigami.Units.gridUnit * 20
        Layout.preferredHeight: popupContent.implicitHeight
        contentWidth: availableWidth
        QQC2.ScrollBar.horizontal.policy: QQC2.ScrollBar.AlwaysOff
        contentHeight: popupContent.implicitHeight

        ColumnLayout {
            id: popupContent

            width: popupScroll.availableWidth
            spacing: Kirigami.Units.largeSpacing

            // Battery
            RowLayout {
                Layout.fillWidth: true
                Layout.margins: Kirigami.Units.largeSpacing
                Layout.bottomMargin: 0
                spacing: Kirigami.Units.gridUnit

                Kirigami.Icon {
                    Layout.alignment: Qt.AlignTop
                    implicitWidth: Kirigami.Units.iconSizes.medium
                    implicitHeight: implicitWidth
                    source: root.batteryIcon
                }
                ColumnLayout {
                    Layout.fillWidth: true
                    spacing: Kirigami.Units.smallSpacing

                    RowLayout {
                        PlasmaComponents.Label {
                            Layout.fillWidth: true
                            elide: Text.ElideRight
                            text: "Battery" + (root.batteryState ? " · " + root.batteryState : "")
                        }
                        PlasmaComponents.Label {
                            text: root.info.percent == null ? "–" : root.info.percent + "%"
                        }
                    }
                    PlasmaComponents.ProgressBar {
                        Layout.fillWidth: true
                        from: 0
                        to: 100
                        value: root.info.percent ?? 0
                    }
                    // Fixed rows: a Repeater would delete and recreate them on every refresh,
                    // and Plasma crashes when that happens while it measures the popup
                    DetailRow {
                        label: root.charging ? "Time to full" : "Time remaining"
                        value: root.remaining
                    }
                    DetailRow {
                        label: root.charging ? "Charging power" : "Power draw"
                        value: root.current >= 50000 && root.info.volt != null && (root.charging || root.discharging) ? (root.current * root.info.volt / 1e12).toFixed(1) + " W" : ""
                    }
                    DetailRow {
                        label: "Battery health"
                        value: root.info.full != null && root.info.design ? Math.round(root.info.full * 100 / root.info.design) + "%" : ""
                    }
                    DetailRow {
                        label: "Charge cycles"
                        value: root.info.cycles ?? ""
                    }
                    DetailRow {
                        label: "CPU temperature"
                        value: root.info.temp != null ? root.info.temp + "°C" : ""
                    }
                    DetailRow {
                        label: "Fans"
                        value: root.info.fan1 == null || root.info.fan2 == null ? "" : root.info.fan1 === 0 && root.info.fan2 === 0 ? "Stopped" : root.info.fan1 + " / " + root.info.fan2 + " RPM"
                    }
                    PlasmaComponents.Label {
                        Layout.fillWidth: true
                        visible: text !== ""
                        wrapMode: Text.Wrap
                        font: Kirigami.Theme.smallFont
                        color: Kirigami.Theme.neutralTextColor
                        text: root.batteryNotes.join("\n")
                    }
                }
            }

            // Batteries of connected devices: headphones, mouse, phone
            // (in a plain Column, because removing items from a Layout causes the crash above)
            Column {
                Layout.fillWidth: true
                Layout.leftMargin: Kirigami.Units.largeSpacing
                Layout.rightMargin: Kirigami.Units.largeSpacing
                spacing: Kirigami.Units.largeSpacing

                Repeater {
                    model: root.kde?.batteryModel ?? null

                    DeviceRow {
                        required property var model

                        visible: !model.IsPowerSupply
                        icon: ({ Mouse: "input-mouse", Keyboard: "input-keyboard", Headphone: "audio-headphones", Headset: "audio-headset", Phone: "smartphone", GamingInput: "input-gamepad", Bluetooth: "bluetooth" })[model.Type] ?? "battery-symbolic"
                        name: model.PrettyName ?? ""
                        percent: model.Percent ?? -1
                    }
                }
                Repeater {
                    // The count, not the list: rows then stay in place when only a level changes
                    model: root.extraDevices.length

                    DeviceRow {
                        required property int index
                        readonly property var device: root.extraDevices[index] ?? null

                        icon: ({ mouse: "input-mouse", keyboard: "input-keyboard", keypad: "input-keyboard", headset: "audio-headset" })[device?.type] ?? "battery-symbolic"
                        name: (device?.name ?? "") + (device?.charging ? " · Charging" : "")
                        percent: device?.percent ?? -1
                    }
                }
            }

            Kirigami.Separator {
                Layout.fillWidth: true
            }

            // Power mode
            RowLayout {
                Layout.fillWidth: true
                Layout.margins: Kirigami.Units.largeSpacing
                Layout.topMargin: 0
                spacing: Kirigami.Units.gridUnit

                Kirigami.Icon {
                    Layout.alignment: Qt.AlignTop
                    implicitWidth: Kirigami.Units.iconSizes.medium
                    implicitHeight: implicitWidth
                    source: "speedometer"
                    isMask: true
                    color: root.currentMode ? root.currentMode.color : Kirigami.Theme.disabledTextColor
                }
                ColumnLayout {
                    Layout.fillWidth: true
                    spacing: Kirigami.Units.smallSpacing

                    RowLayout {
                        PlasmaComponents.Label {
                            Layout.fillWidth: true
                            text: "Power mode"
                        }
                        PlasmaComponents.Label {
                            text: root.currentMode ? root.currentMode.name + " · " + root.currentMode.hint : "–"
                        }
                    }
                    PlasmaComponents.Slider {
                        id: slider
                        Layout.fillWidth: true
                        Accessible.name: "Power mode"
                        from: 0
                        to: Math.max(1, root.visibleModes.length - 1)
                        stepSize: 1
                        snapMode: PlasmaComponents.Slider.SnapAlways
                        // Depends on "to" as well: the number of stops changes with the power source
                        value: Math.min(to, Math.max(0, root.modeIndex))
                        onMoved: root.pick(Math.round(value))
                    }
                    // Coloured stops, aligned with the slider positions and clickable
                    Item {
                        Layout.fillWidth: true
                        implicitHeight: Kirigami.Units.gridUnit

                        Repeater {
                            model: root.visibleModes

                            Rectangle {
                                id: stop
                                required property var modelData
                                required property int index
                                readonly property bool selected: index === root.modeIndex

                                width: Math.round(Kirigami.Units.gridUnit * (selected ? 0.8 : 0.55))
                                height: width
                                radius: width / 2
                                anchors.verticalCenter: parent.verticalCenter
                                x: slider.handle.width / 2 + index * (parent.width - slider.handle.width) / slider.to - width / 2
                                color: modelData.color
                                opacity: selected ? 1 : 0.6
                                border.width: 1
                                border.color: Qt.alpha(Kirigami.Theme.textColor, 0.4)

                                MouseArea {
                                    anchors.fill: parent
                                    anchors.margins: -Kirigami.Units.smallSpacing
                                    cursorShape: Qt.PointingHandCursor
                                    onClicked: root.pick(stop.index)
                                }
                            }
                        }
                    }
                    PlasmaComponents.Label {
                        Layout.fillWidth: true
                        visible: text !== ""
                        wrapMode: Text.Wrap
                        textFormat: Text.PlainText
                        font: Kirigami.Theme.smallFont
                        color: root.error ? Kirigami.Theme.negativeTextColor : Kirigami.Theme.neutralTextColor
                        text: root.modeNotes.join("\n")
                    }
                }
            }

            Kirigami.Separator {
                Layout.fillWidth: true
                visible: root.kde !== null
            }

            // Sleep and screen locking
            RowLayout {
                visible: root.kde !== null
                Layout.fillWidth: true
                Layout.margins: Kirigami.Units.largeSpacing
                Layout.topMargin: 0
                spacing: Kirigami.Units.gridUnit

                Kirigami.Icon {
                    Layout.alignment: Qt.AlignTop
                    implicitWidth: Kirigami.Units.iconSizes.medium
                    implicitHeight: implicitWidth
                    source: root.blocked ? "system-suspend-inhibited" : "system-suspend-uninhibited"
                }
                ColumnLayout {
                    Layout.fillWidth: true
                    spacing: Kirigami.Units.smallSpacing

                    RowLayout {
                        PlasmaComponents.Label {
                            Layout.fillWidth: true
                            elide: Text.ElideRight
                            text: "Sleep and screen locking"
                        }
                        PlasmaComponents.Label {
                            text: root.blocked ? "Blocked" : "Automatic"
                        }
                    }
                    PlasmaComponents.Switch {
                        id: blockSwitch

                        Layout.fillWidth: true
                        text: "Block manually"
                        checked: root.kde?.manuallyBlocked ?? false
                        onClicked: {
                            root.kde.toggleBlock();
                            blockSync.restart();
                        }

                        // Moves the switch back when the block could not be changed.
                        Timer {
                            id: blockSync
                            interval: 1500
                            onTriggered: blockSwitch.checked = Qt.binding(() => root.kde?.manuallyBlocked ?? false)
                        }
                    }
                    PlasmaComponents.Label {
                        Layout.fillWidth: true
                        visible: root.kde?.blockFailed ?? false
                        wrapMode: Text.Wrap
                        font: Kirigami.Theme.smallFont
                        color: Kirigami.Theme.negativeTextColor
                        text: "Could not change the sleep block."
                    }
                    Column {
                        Layout.fillWidth: true
                        visible: (root.kde?.requests.length ?? 0) > 0
                        spacing: Kirigami.Units.smallSpacing

                        Repeater {
                            model: root.kde?.requests ?? []

                            RowLayout {
                                id: request
                                required property var modelData

                                width: parent?.width ?? 0
                                spacing: Kirigami.Units.smallSpacing

                                Kirigami.Icon {
                                    implicitWidth: Kirigami.Units.iconSizes.small
                                    implicitHeight: implicitWidth
                                    source: request.modelData.icon || "application-x-executable"
                                }
                                PlasmaComponents.Label {
                                    Layout.fillWidth: true
                                    wrapMode: Text.Wrap
                                    textFormat: Text.PlainText
                                    font: Kirigami.Theme.smallFont
                                    text: (request.modelData.prettyName || request.modelData.appName) + ": " + root.describeRequest(request.modelData) + (request.modelData.reason ? " (" + request.modelData.reason + ")" : "")
                                }
                                PlasmaComponents.Button {
                                    text: request.modelData.allowed ? "Unblock" : "Allow"
                                    onClicked: root.kde.setAllowed(request.modelData, !request.modelData.allowed)
                                }
                            }
                        }
                    }
                }
            }
            Item {
                Layout.fillHeight: true
            }
        }
    }
}
