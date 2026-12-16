#!/usr/bin/env python3
"""Temperature history and fan curves.

The laptop's embedded controller (EC) only knows "automatic", "maximum" and a fixed percentage.
A custom curve therefore runs here: every two seconds the temperature is read and, when needed,
a new fixed percentage is written.
"""

import glob
import json
import logging
import os
import threading
import time
from collections import deque

log = logging.getLogger("DAMXDaemon")

CURVES_PATH = "/etc/DAMX_Daemon/fan_curves.json"
# /run is emptied on every boot, so the history survives a daemon restart but not a reboot
HISTORY_PATH = "/run/damx-history.json"

TICK_SECONDS = 2
HISTORY_INTERVAL = 10
HISTORY_LIMIT = 7 * 24 * 3600 // HISTORY_INTERVAL
HISTORY_SAVE_INTERVAL = 300

MIN_TEMP, MAX_TEMP = 30, 100
MIN_SPEED = 20  # below this the fans stall and restart over and over
SAFETY_TEMP = 95  # from here on both fans run at full speed, whatever the curve says
SAFETY_END = 90  # and stay there until it has cooled down to this
# Every write makes the firmware drop its own minimum speed and find it again, which can be heard.
# So small changes are skipped, and slowing down is less urgent than speeding up.
MIN_RISE = 3
MIN_DROP = 6

DEFAULT_CURVE = [[40, 20], [50, 25], [60, 35], [70, 50], [80, 70], [90, 100]]
# The firmware keeps the fans automatic in this mode
MODES_WITHOUT_CURVE = ("quiet",)


def uptime():
    """Seconds since boot, including time spent asleep. Unlike the clock it never jumps."""
    return time.clock_gettime(time.CLOCK_BOOTTIME)


def read_int(path):
    try:
        with open(path) as f:
            return int(f.read())
    except (OSError, ValueError):
        return None


def write_json(path, data):
    """Replace the file in one step, so a crash cannot leave half a file."""
    temporary = path + ".tmp"
    with open(temporary, "w") as f:
        json.dump(data, f)
    os.replace(temporary, path)


def speed_at(curve, temp):
    """Speed on the curve at this temperature; flat before the first and after the last point."""
    if temp <= curve[0][0]:
        return curve[0][1]
    for (t1, s1), (t2, s2) in zip(curve, curve[1:]):
        if temp <= t2:
            return round(s1 + (s2 - s1) * (temp - t1) / (t2 - t1))
    return curve[-1][1]


def check_curve(curve):
    """Return a clean copy of the curve, or raise ValueError."""
    if not isinstance(curve, list) or not 2 <= len(curve) <= 12:
        raise ValueError("A fan curve needs 2 to 12 points")
    clean = []
    for point in curve:
        if not isinstance(point, list) or len(point) != 2 or not all(type(v) is int for v in point):
            raise ValueError("Every point of a fan curve must be [temperature, speed] in whole numbers")
        temp, speed = point
        if not MIN_TEMP <= temp <= MAX_TEMP or not MIN_SPEED <= speed <= 100:
            raise ValueError(f"Fan curve point out of range: {temp} °C, {speed}%")
        if clean and (temp <= clean[-1][0] or speed < clean[-1][1]):
            raise ValueError("A fan curve must rise from left to right")
        clean.append([temp, speed])
    return clean


class Sensors:
    """CPU and GPU temperature without waking a sleeping graphics card."""

    def __init__(self):
        self.cpu_path = None
        self.gpu_path = None

    def find(self):
        # The numbers of the hwmon folders change between boots and driver reloads
        self.cpu_path = self.gpu_path = None
        acer_cpu = None
        for folder in glob.glob("/sys/class/hwmon/hwmon*"):
            try:
                with open(os.path.join(folder, "name")) as f:
                    name = f.read().strip()
            except OSError:
                continue
            if name in ("k10temp", "zenpower", "coretemp"):
                self.cpu_path = os.path.join(folder, "temp1_input")
            elif name == "acer":
                acer_cpu = os.path.join(folder, "temp1_input")
                # Measured by the EC, so reading it does not touch the graphics card
                self.gpu_path = os.path.join(folder, "temp2_input")
        self.cpu_path = self.cpu_path or acer_cpu

    @staticmethod
    def _read(path):
        value = read_int(path) if path else None
        return value / 1000 if value and value > 0 else None

    def read(self):
        cpu, gpu = self._read(self.cpu_path), self._read(self.gpu_path)
        if cpu is None or gpu is None:
            self.find()
            cpu, gpu = self._read(self.cpu_path), self._read(self.gpu_path)
        return cpu, gpu


class History:
    """Temperatures since boot, one averaged sample every HISTORY_INTERVAL seconds."""

    def __init__(self, path=HISTORY_PATH):
        self.path = path
        self.samples = deque(maxlen=HISTORY_LIMIT)
        self.lock = threading.Lock()
        self.pending = []
        self.last_save = uptime()
        try:
            with open(path) as f:
                self.samples.extend(json.load(f))
        except FileNotFoundError:
            pass
        except (OSError, ValueError) as e:
            log.warning(f"Could not read the temperature history: {e}")

    @staticmethod
    def _mean(values):
        values = [v for v in values if v is not None]
        return round(sum(values) / len(values), 1) if values else None

    def add(self, now, cpu, gpu):
        # After sleep, do not average across the gap
        if self.pending and now - self.pending[-1][0] > HISTORY_INTERVAL:
            self.pending.clear()
        self.pending.append((now, cpu, gpu))
        if now - self.pending[0][0] < HISTORY_INTERVAL - TICK_SECONDS:
            return
        sample = [round(now), self._mean([p[1] for p in self.pending]), self._mean([p[2] for p in self.pending])]
        self.pending.clear()
        with self.lock:
            self.samples.append(sample)
        if now - self.last_save >= HISTORY_SAVE_INTERVAL:
            self.save()

    def save(self):
        self.last_save = uptime()
        with self.lock:
            samples = list(self.samples)
        try:
            write_json(self.path, samples)
        except OSError as e:
            log.warning(f"Could not save the temperature history: {e}")

    def get(self, seconds=0, points=300):
        """The last `seconds` (0: everything), averaged down to about `points` samples."""
        points = max(10, min(int(points), 1000))
        now = uptime()
        with self.lock:
            samples = [s for s in self.samples if not seconds or s[0] >= now - seconds]
        if not samples:
            return {"now": now, "interval": HISTORY_INTERVAL, "samples": []}
        width = max(HISTORY_INTERVAL, (now - samples[0][0]) / points)
        if width > HISTORY_INTERVAL:
            buckets = {}
            for sample in samples:
                buckets.setdefault(int(sample[0] / width), []).append(sample)
            samples = [[round(self._mean([s[0] for s in b])), self._mean([s[1] for s in b]),
                        self._mean([s[2] for s in b])] for b in buckets.values()]
        return {"now": now, "interval": width, "samples": samples}


class FanController:
    """Records the temperatures and runs the custom fan curve of the active power mode.

    Every power mode remembers whether it uses the laptop's automatic fans or a custom curve.
    A fixed or maximum speed lasts until the power mode changes.
    """

    def __init__(self, manager, curves_path=CURVES_PATH, history=None, sensors=None):
        self.manager = manager
        self.curves_path = curves_path
        self.history = history or History()
        self.sensors = sensors or Sensors()
        self.lock = threading.RLock()
        self.stop_event = threading.Event()
        self.thread = None
        self.modes = self._load()
        self.mode = None
        self.override = False  # a fixed or maximum speed is set by hand
        self._restart_curve()

    def _restart_curve(self):
        self.smooth = [None, None]
        self.written = None
        self.too_hot = False

    def _load(self):
        try:
            with open(self.curves_path) as f:
                stored = json.load(f)
            return {mode: {"enabled": bool(entry["enabled"]), "cpu": check_curve(entry["cpu"]),
                           "gpu": check_curve(entry["gpu"])} for mode, entry in stored.items()}
        except FileNotFoundError:
            pass
        except (OSError, ValueError, KeyError, TypeError, AttributeError) as e:
            log.error(f"Ignoring the saved fan curves: {e}")
        return {}

    def _save(self):
        os.makedirs(os.path.dirname(self.curves_path), exist_ok=True)
        write_json(self.curves_path, self.modes)

    def _curve_enabled(self, mode):
        return mode not in MODES_WITHOUT_CURVE and self.modes.get(mode, {}).get("enabled", False)

    def _curve_running(self):
        return not self.override and self._curve_enabled(self.mode)

    # --- Used by the socket commands -----------------------------------------------------------

    def status(self):
        with self.lock:
            # The firmware sometimes fails to answer for a moment
            mode = self.manager.get_thermal_profile() or self.mode
            entry = self.modes.get(mode, {})
            speeds = self.manager.get_fan_speed()
            if mode == self.mode and self._curve_running():
                state = "curve"
            elif speeds == ("0", "0"):
                state = "auto"
            else:
                state = "max" if speeds == ("100", "100") else "fixed"
            return {"state": state, "curve_allowed": mode not in MODES_WITHOUT_CURVE,
                    "cpu": entry.get("cpu", DEFAULT_CURVE), "gpu": entry.get("gpu", DEFAULT_CURVE),
                    "min_speed": MIN_SPEED, "safety_temp": SAFETY_TEMP}

    def set_curve(self, mode, cpu, gpu):
        """Save the curve for this power mode and start using it."""
        if mode in MODES_WITHOUT_CURVE or mode not in self.manager.get_thermal_profile_choices():
            raise ValueError(f"No fan curve possible in mode '{mode}'")
        entry = {"enabled": True, "cpu": check_curve(cpu), "gpu": check_curve(gpu)}
        with self.lock:
            self.modes[mode] = entry
            self._save()
            if mode == self.mode:
                self.override = False
                self._restart_curve()
                self._control(*self.sensors.read())

    def set_speed(self, cpu, gpu):
        """Automatic (0, 0), maximum (100, 100) or a fixed speed."""
        with self.lock:
            if not self.manager.set_fan_speed(cpu, gpu):
                return False
            self.override = (cpu, gpu) != (0, 0)
            if not self.override and self.modes.get(self.mode, {}).get("enabled"):
                self.modes[self.mode]["enabled"] = False
                self._save()
            return True

    def mode_changed(self):
        """Switch the fans to what the new power mode uses."""
        with self.lock:
            mode = self.manager.get_thermal_profile()
            if not mode or mode == self.mode:
                return
            first = self.mode is None
            self.mode = mode
            self.override = False
            self._restart_curve()
            if self._curve_enabled(mode):
                self._control(*self.sensors.read())
            elif not first:
                self.manager.set_fan_speed(0, 0)
            elif self.manager.get_fan_speed() != ("0", "0"):
                self.override = True  # set by hand before the daemon was restarted

    # --- Control loop --------------------------------------------------------------------------

    def _smoothed(self, index, temp):
        """Follow rising temperatures quickly and falling ones slowly, so the fans do not hunt."""
        old = self.smooth[index]
        if temp is None or old is None:
            self.smooth[index] = temp
        else:
            self.smooth[index] = old + (temp - old) * (0.5 if temp > old else 0.1)
        return self.smooth[index]

    def _control(self, cpu, gpu):
        if cpu is None:
            # Blind: give the fans back to the laptop until the sensor returns
            if self.written != (0, 0) and self.manager.set_fan_speed(0, 0):
                log.error("No CPU temperature, fans are back on automatic")
                self.written = (0, 0)
            return

        entry = self.modes[self.mode]
        smooth_cpu = self._smoothed(0, cpu)
        smooth_gpu = self._smoothed(1, gpu)
        self.too_hot = max(cpu, gpu or 0) >= (SAFETY_END if self.too_hot else SAFETY_TEMP)
        if self.too_hot:
            target = (100, 100)
        else:
            target = (speed_at(entry["cpu"], smooth_cpu),
                      speed_at(entry["gpu"], smooth_cpu if smooth_gpu is None else smooth_gpu))

        # The driver restores an old speed by itself when the charger is plugged in or out
        actual = self.manager.get_fan_speed()
        if self.written and actual == tuple(map(str, self.written)):
            changes = [new - old for new, old in zip(target, self.written)]
            if not any(change >= MIN_RISE or change <= -MIN_DROP or (change and new == 100)
                       for change, new in zip(changes, target)):
                return
        if self.manager.set_fan_speed(*target):
            self.written = target

    def _loop(self):
        while not self.stop_event.is_set():
            try:
                cpu, gpu = self.sensors.read()
                self.history.add(uptime(), cpu, gpu)
                if "fan_speed" in self.manager.available_features:
                    with self.lock:
                        self.mode_changed()
                        if not self.stop_event.is_set() and self._curve_running():
                            self._control(cpu, gpu)
            except Exception as e:
                log.exception(f"Fan control failed: {e}")
            self.stop_event.wait(TICK_SECONDS)

    def start(self):
        self.thread = threading.Thread(target=self._loop, daemon=True, name="DAMX-FanControl")
        self.thread.start()

    def stop(self):
        """Stop the loop. Nobody would adjust the speed any more, so leave the fans on automatic."""
        self.stop_event.set()
        if self.thread:
            self.thread.join(timeout=5)
        with self.lock:
            if self._curve_running():
                self.manager.set_fan_speed(0, 0)
        self.history.save()
