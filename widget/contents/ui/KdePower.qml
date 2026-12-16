import QtQuick
import org.kde.plasma.private.battery as Battery
import org.kde.plasma.private.batterymonitor as Monitor

// Wraps the private modules behind KDE's own battery applet. Loaded through a
// Loader so that a Plasma update breaking them only disables the parts using it.
QtObject {
    readonly property string manualReason: "NitroDial: blocked manually"

    readonly property bool manuallyBlocked: inhibition.isManuallyInhibited
    readonly property bool blockFailed: inhibition.isManuallyInhibitedError
    readonly property bool blocked: manuallyBlocked || inhibition.hasInhibition
    // Apps that ask to keep the computer awake, without our own manual block.
    // Sleep and screen locking ("idle") arrive as separate entries, so join them.
    readonly property var requests: {
        const joined = new Map();
        for (const i of inhibition.requestedInhibitions) {
            if (i.reason === manualReason) {
                continue;
            }
            const key = i.appName + "\n" + i.reason;
            const known = joined.get(key);
            if (known) {
                known.behaviors = known.behaviors.concat(Array.from(i.behaviors));
                known.active = known.active || i.active;
                known.allowed = known.allowed && i.allowed;
            } else {
                joined.set(key, { appName: i.appName, prettyName: i.prettyName, icon: i.icon, reason: i.reason, behaviors: Array.from(i.behaviors), active: i.active, allowed: i.allowed });
            }
        }
        return Array.from(joined.values());
    }

    readonly property var profileHolds: Array.from(profiles.profileHolds)
    readonly property string degradation: profiles.degradationReason
    readonly property int chargeLimit: batteries.chargeStopThreshold
    readonly property var batteryModel: batteries

    function toggleBlock() {
        if (inhibition.isManuallyInhibited) {
            inhibition.uninhibit();
        } else {
            inhibition.inhibit(manualReason);
        }
    }
    function setAllowed(request, allowed) {
        inhibition.setInhibitionAllowed(request.appName, request.reason, allowed);
    }

    readonly property var inhibition: Monitor.InhibitionControl {
        isSilent: true
    }
    readonly property var profiles: Monitor.PowerProfilesControl {
        isSilent: true
    }
    readonly property var batteries: Battery.BatteryControlModel {}
}
