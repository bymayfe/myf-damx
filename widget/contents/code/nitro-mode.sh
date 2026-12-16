#!/bin/sh
# Helper for the NitroDial widget.
#   status        profile, power source and battery level (cheap, read straight from sysfs)
#   status full   also battery details, CPU temperature and fan speeds
#   devices       batteries the kernel does not report: USB headsets through headsetcontrol,
#                 Razer mice and keyboards through OpenRazer
#   set <mode>    switch mode through the DAMX daemon, which also sets the fans for it
# The daemon logs every request, so polling deliberately avoids its socket.

read_file() { value=; [ -r "$1" ] && read -r value < "$1"; printf '%s' "$value"; }

status() {
    profile=$(read_file /sys/firmware/acpi/platform_profile)
    # "custom" means the platform drivers disagree; the Acer one decides the mode
    if [ "$profile" = custom ]; then
        for p in /sys/class/platform-profile/*; do
            [ "$(read_file "$p/name")" = acer-wmi ] && profile=$(read_file "$p/profile")
        done
    fi
    ac=0
    for f in /sys/class/power_supply/A*/online; do
        [ "$(read_file "$f")" = 1 ] && ac=1
    done
    bat=
    for b in /sys/class/power_supply/BAT*; do
        [ -r "$b/capacity" ] && bat=$b && break
    done
    percent=null; state=
    [ -n "$bat" ] && percent=$(read_file "$bat/capacity") && state=$(read_file "$bat/status")
    temp=null; fan1=null; fan2=null
    now=null; full=null; design=null; current=null; volt=null; cycles=null
    if [ "$1" = full ]; then
        for h in /sys/class/hwmon/hwmon*; do
            case $(read_file "$h/name") in
                k10temp|coretemp) t=$(read_file "$h/temp1_input"); [ -n "$t" ] && temp=$((t / 1000)) ;;
                acer) fan1=$(read_file "$h/fan1_input"); fan2=$(read_file "$h/fan2_input") ;;
            esac
        done
        if [ -n "$bat" ]; then
            now=$(read_file "$bat/charge_now")
            full=$(read_file "$bat/charge_full")
            design=$(read_file "$bat/charge_full_design")
            current=$(read_file "$bat/current_now")
            volt=$(read_file "$bat/voltage_now")
            cycles=$(read_file "$bat/cycle_count")
        fi
    fi
    printf '{"profile":"%s","ac":%s,"temp":%s,"fan1":%s,"fan2":%s,' \
        "$profile" "$ac" "$temp" "${fan1:-null}" "${fan2:-null}"
    # Battery charge in µAh, current in µA, voltage in µV
    printf '"percent":%s,"state":"%s","now":%s,"full":%s,"design":%s,"current":%s,"volt":%s,"cycles":%s}\n' \
        "${percent:-null}" "$state" "${now:-null}" "${full:-null}" "${design:-null}" \
        "${current:-null}" "${volt:-null}" "${cycles:-null}"
}

# Prints a JSON list; tools that are not installed are skipped
devices() {
    python3 -I - <<'PY'
import json, subprocess

def run(*command):
    try:
        return json.loads(subprocess.run(command, capture_output=True, text=True, timeout=15).stdout)
    except (OSError, subprocess.TimeoutExpired, ValueError):
        return {}

def razer(path, interface, method):
    reply = run("busctl", "--user", "--json=short", "call", "org.razer", path, interface, method)
    return reply.get("data", [None])[0]

found = []
for d in run("headsetcontrol", "-b", "-o", "json").get("devices", []):
    battery = d.get("battery") or {}
    if battery.get("status") in ("BATTERY_AVAILABLE", "BATTERY_CHARGING") and battery.get("level", -1) >= 0:
        found.append({"name": d.get("product") or d.get("device") or "Headset", "type": "headset",
                      "percent": battery["level"], "charging": battery["status"] == "BATTERY_CHARGING"})

for serial in razer("/org/razer", "razer.devices", "getDevices") or []:
    path = "/org/razer/device/" + serial
    # Missing on wired devices, 0 or below while the device is asleep or off
    level = razer(path, "razer.device.power", "getBattery")
    if level is None or level <= 0:
        continue
    found.append({"name": razer(path, "razer.device.misc", "getDeviceName") or "Razer",
                  "type": razer(path, "razer.device.misc", "getDeviceType") or "",
                  "percent": round(level), "charging": bool(razer(path, "razer.device.power", "isCharging"))})

print(json.dumps(found))
PY
}

set_mode() {
    case $1 in
        low-power|quiet|balanced|balanced-performance|performance) ;;
        *) echo "unknown mode: $1" >&2; exit 2 ;;
    esac
    python3 -I - "$1" <<'PY'
import json, socket, sys

def request(command, params):
    with socket.socket(socket.AF_UNIX) as s:
        s.settimeout(5)
        s.connect("/var/run/DAMX.sock")
        s.sendall(json.dumps({"command": command, "params": params}).encode())
        reply = json.loads(s.recv(65536))
    if not reply.get("success"):
        sys.exit(reply.get("error") or command + " failed")

try:
    request("set_thermal_profile", {"profile": sys.argv[1]})
except OSError as e:
    sys.exit(f"DAMX daemon: {e}")
PY
}

case $1 in
    status) status "$2" ;;
    devices) devices ;;
    set) set_mode "$2" ;;
    *) echo "usage: $0 status [full] | devices | set <mode>" >&2; exit 2 ;;
esac
