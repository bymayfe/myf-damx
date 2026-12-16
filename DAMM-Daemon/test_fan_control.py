#!/usr/bin/env python3
"""Run with: python3 -m unittest discover -s DAMM-Daemon"""

import os
import tempfile
import unittest
from unittest import mock

import FanControl
from FanControl import FanController, History, check_curve, speed_at

CURVE = [[40, 20], [60, 40], [80, 80]]


class FakeManager:
    """Behaves like the driver: remembers the mode and the last speed."""
    available_features = {"fan_speed"}

    def __init__(self):
        self.mode, self.speed, self.writes = "balanced", ("0", "0"), 0

    def get_thermal_profile(self):
        return self.mode

    def get_thermal_profile_choices(self):
        return ["quiet", "balanced", "performance"]

    def get_fan_speed(self):
        return self.speed

    def set_fan_speed(self, cpu, gpu):
        self.speed, self.writes = (str(cpu), str(gpu)), self.writes + 1
        return True


class FakeSensors:
    cpu, gpu = 50, 50

    def read(self):
        return self.cpu, self.gpu


class CurveTest(unittest.TestCase):
    def test_speed_between_and_outside_points(self):
        self.assertEqual([speed_at(CURVE, t) for t in (10, 40, 50, 70, 80, 99)], [20, 20, 30, 60, 80, 80])

    def test_bad_curves_are_refused(self):
        for bad in (None, [], [[40, 20]], [[40, 20], [40, 30]], [[40, 50], [60, 40]], [[40, 5], [60, 40]],
                    [[40, 20], [60, 101]], [[40, 20], ["60", 40]], [[40, 20], [60, True]], [[40, 20], 5]):
            with self.assertRaises(ValueError, msg=str(bad)):
                check_curve(bad)


class ControllerTest(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.manager, self.sensors = FakeManager(), FakeSensors()
        self.fans = self.start()

    def start(self):
        fans = FanController(self.manager, os.path.join(self.folder.name, "curves.json"),
                             History(os.path.join(self.folder.name, "history.json")), self.sensors)
        fans.mode_changed()
        return fans

    def tick(self, count=1):
        for _ in range(count):
            self.fans.mode_changed()
            if self.fans._curve_running():
                self.fans._control(*self.sensors.read())

    def assertAbout(self, cpu, gpu):
        """Small differences are deliberately not written."""
        for actual, wanted in zip(self.manager.speed, (cpu, gpu)):
            self.assertLess(abs(int(actual) - wanted), FanControl.MIN_RISE)

    def test_curve_follows_temperature(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.assertEqual(self.manager.speed, ("30", "30"))
        self.sensors.cpu = 70
        self.tick(15)
        self.assertAbout(60, 30)
        writes = self.manager.writes
        self.tick(20)
        self.assertEqual(self.manager.writes, writes, "a steady temperature must not cause writes")

    def test_each_mode_keeps_its_own_choice(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.manager.mode = "performance"
        self.tick()
        self.assertEqual((self.manager.speed, self.fans.status()["state"]), (("0", "0"), "auto"))
        self.manager.mode = "balanced"
        self.tick()
        self.assertEqual((self.manager.speed, self.fans.status()["state"]), (("30", "30"), "curve"))

    def test_fixed_speed_lasts_until_mode_change(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.fans.set_speed(77, 77)
        self.tick(3)
        self.assertEqual((self.manager.speed, self.fans.status()["state"]), (("77", "77"), "fixed"))
        self.manager.mode = "performance"
        self.tick()
        self.manager.mode = "balanced"
        self.tick()
        self.assertEqual(self.fans.status()["state"], "curve")

    def test_automatic_turns_the_curve_off_but_keeps_its_points(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.fans.set_speed(0, 0)
        self.tick(3)
        self.fans = self.start()
        self.assertEqual(self.fans.status()["state"], "auto")
        self.assertEqual(self.fans.status()["cpu"], CURVE)

    def test_curve_survives_a_restart(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.fans.stop()
        self.assertEqual(self.manager.speed, ("0", "0"))
        self.fans = self.start()
        self.assertEqual(self.manager.speed, ("30", "30"))

    def test_too_hot_means_full_speed(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.sensors.gpu = 96
        self.tick()
        self.assertEqual(self.manager.speed, ("100", "100"))
        self.sensors.gpu = 92
        self.tick()
        self.assertEqual(self.manager.speed, ("100", "100"))
        self.sensors.gpu = 60
        self.tick(60)
        self.assertEqual(self.fans.status()["state"], "curve")
        self.assertLess(int(self.manager.speed[0]), 30 + FanControl.MIN_DROP)

    def test_lost_sensors(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.sensors.gpu = None
        self.sensors.cpu = 70
        self.tick(15)
        self.assertAbout(60, 60)  # the GPU fan follows the CPU
        self.sensors.cpu = None
        self.tick()
        self.assertEqual(self.manager.speed, ("0", "0"))
        self.sensors.cpu = 70
        self.tick()
        self.assertAbout(60, 60)

    def test_driver_restoring_an_old_speed_is_corrected(self):
        self.fans.set_curve("balanced", CURVE, CURVE)
        self.manager.speed = ("88", "88")
        self.tick()
        self.assertEqual(self.manager.speed, ("30", "30"))

    def test_quiet_and_unknown_modes_refuse_a_curve(self):
        for mode in ("quiet", "nonsense", ""):
            with self.assertRaises(ValueError):
                self.fans.set_curve(mode, CURVE, CURVE)

    def test_damaged_file_is_ignored(self):
        with open(self.fans.curves_path, "w") as f:
            f.write('{"balanced": {"enabled": true, "cpu": [[1, 2]]}}')
        self.assertEqual(self.start().modes, {})


class HistoryTest(unittest.TestCase):
    def test_average_gap_window_and_reload(self):
        with tempfile.TemporaryDirectory() as folder:
            path = os.path.join(folder, "history.json")
            history = History(path)
            now = 1000
            with mock.patch.object(FanControl, "uptime", lambda: now):
                history.last_save = now
                for i in range(5 * 1000):
                    now += 2
                    history.add(now, 40, None)
                now += 5000  # asleep
                for i in range(50):
                    now += 2
                    history.add(now, 60, 50)
                self.assertEqual(len(history.samples), 1010)
                short = history.get(seconds=100)["samples"]
                self.assertTrue(all(s[1:] == [60, 50] for s in short))
                everything = history.get(points=100)
                self.assertLessEqual(len(everything["samples"]), 101)
                steps = [b[0] - a[0] for a, b in zip(everything["samples"], everything["samples"][1:])]
                self.assertGreater(max(steps), 4000)
                history.save()
                self.assertEqual(list(History(path).samples), list(history.samples))


if __name__ == "__main__":
    unittest.main()
