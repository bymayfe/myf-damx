using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace DivAcerManagerMax;

public partial class Dashboard : UserControl, INotifyPropertyChanged
{
    private const int REFRESH_INTERVAL_MS = 2000; // 2 seconds

    // Timer to refresh dynamic system metrics
    private readonly DispatcherTimer _refreshTimer;

    // Cache for system info paths
    private readonly Dictionary<string, string> _systemInfoPaths = new();

    private string? _batteryDir;
    private int _batteryPercentageInt;
    private string _batteryStatus;
    private string _batteryTimeRemainingString = "–";
    private string _batteryTimeLabel = "Time left";
    private string _batteryHealth = "–";
    private int _cpuFanSpeedRpm;
    private string _cpuName;
    private double _cpuTemp;
    private double _cpuUsage;

    public bool _fanPathsSearched;
    private int _gpuFanSpeedRpm;
    private string _gpuName;
    private double _gpuTemp;
    private GpuType _gpuType = GpuType.Unknown;
    private double _gpuUsage;
    private bool _hasBattery;
    private string _kernelVersion;
    private string _osVersion;
    private string _ramTotal;
    private double _ramUsage;
    private LineSeries<DateTimePoint> _cpuTempSeries;
    private LineSeries<DateTimePoint> _gpuTempSeries;
    private Axis _timeAxis;

    public Dashboard()
    {
        InitializeComponent();
        DataContext = this;

        BatteryStatus = "Unknown";

        // Fetch static system information once at initialization
        InitializeStaticSystemInfo();

        // Setup refresh timer for dynamic metrics
        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(REFRESH_INTERVAL_MS)
        };
        _refreshTimer.Tick += RefreshDynamicMetrics;
        _refreshTimer.Start();

        // Initial refresh of dynamic metrics
        RefreshDynamicMetricsAsync();
    }

    public string CpuName
    {
        get => _cpuName;
        set => SetProperty(ref _cpuName, value);
    }

    public string GpuName
    {
        get => _gpuName;
        set => SetProperty(ref _gpuName, value);
    }

    public int CpuFanSpeedRPM
    {
        get => _cpuFanSpeedRpm;
        set => SetProperty(ref _cpuFanSpeedRpm, value);
    }

    public int GpuFanSpeedRPM
    {
        get => _gpuFanSpeedRpm;
        set => SetProperty(ref _gpuFanSpeedRpm, value);
    }

    public string OsVersion
    {
        get => _osVersion;
        set => SetProperty(ref _osVersion, value);
    }

    public string KernelVersion
    {
        get => _kernelVersion;
        set => SetProperty(ref _kernelVersion, value);
    }

    public string RamTotal
    {
        get => _ramTotal;
        set => SetProperty(ref _ramTotal, value);
    }

    public double CpuTemp
    {
        get => _cpuTemp;
        set => SetProperty(ref _cpuTemp, value);
    }

    public double GpuTemp
    {
        get => _gpuTemp;
        set => SetProperty(ref _gpuTemp, value);
    }

    public double CpuUsage
    {
        get => _cpuUsage;
        set => SetProperty(ref _cpuUsage, value);
    }

    public double RamUsage
    {
        get => _ramUsage;
        set => SetProperty(ref _ramUsage, value);
    }

    public double GpuUsage
    {
        get => _gpuUsage;
        set => SetProperty(ref _gpuUsage, value);
    }

    public string BatteryStatus
    {
        get => _batteryStatus;
        set => SetProperty(ref _batteryStatus, value);
    }

    public int BatteryPercentageInt
    {
        get => _batteryPercentageInt;
        set => SetProperty(ref _batteryPercentageInt, value);
    }

    public string BatteryTimeRemainingString
    {
        get => _batteryTimeRemainingString;
        set => SetProperty(ref _batteryTimeRemainingString, value);
    }

    public string BatteryTimeLabel
    {
        get => _batteryTimeLabel;
        set => SetProperty(ref _batteryTimeLabel, value);
    }

    public string BatteryHealth
    {
        get => _batteryHealth;
        set => SetProperty(ref _batteryHealth, value);
    }

    public bool HasBattery
    {
        get => _hasBattery;
        set => SetProperty(ref _hasBattery, value);
    }

    // INotifyPropertyChanged implementation
    public event PropertyChangedEventHandler? PropertyChanged;

    private void RefreshDynamicMetrics(object? sender, EventArgs e)
    {
        RefreshDynamicMetricsAsync();
    }

    private async void RefreshDynamicMetricsAsync()
    {
        try
        {
            var metricsData = await Task.Run(() =>
            {
                var data = new MetricsData();

                // Update CPU metrics
                data.CpuUsage = GetCpuUsage();
                data.CpuTemp = GetCpuTemperature();

                // Update fan metrics - now using cached paths
                var fanSpeeds = GetFanSpeeds();
                data.CpuFanSpeedRPM = fanSpeeds.cpuFan;
                data.GpuFanSpeedRPM = fanSpeeds.gpuFan;

                // Update RAM metrics
                data.RamUsage = GetRamUsage();

                // Update GPU metrics
                var gpuMetrics = GetGpuMetrics();
                data.GpuTemp = gpuMetrics.temperature;
                data.GpuUsage = gpuMetrics.usage;

                // Update battery metrics
                var batteryInfo = GetBatteryInfo();
                data.BatteryPercentage = batteryInfo.percentage;
                data.BatteryStatus = batteryInfo.status;
                data.BatteryTimeRemaining = FormatHours(batteryInfo.timeRemaining);
                return data;
            });

            // Update UI from UI thread
            Dispatcher.UIThread.Post(() =>
            {
                // Apply the collected metrics to UI-bound properties
                CpuUsage = metricsData.CpuUsage;
                CpuTemp = metricsData.CpuTemp;
                RamUsage = metricsData.RamUsage;
                GpuTemp = metricsData.GpuTemp;
                GpuUsage = metricsData.GpuUsage;
                BatteryPercentageInt = metricsData.BatteryPercentage;
                BatteryStatus = metricsData.BatteryStatus;
                BatteryTimeLabel = metricsData.BatteryStatus == "Charging" ? "Time to full" : "Time left";
                BatteryTimeRemainingString = metricsData.BatteryTimeRemaining;
                CpuFanSpeedRPM = metricsData.CpuFanSpeedRPM;
                GpuFanSpeedRPM = metricsData.GpuFanSpeedRPM;
            });
        }
        catch (Exception ex)
        {
            // Log exception if needed
            Console.WriteLine($"Error updating metrics: {ex.Message}");
        }
    }

    private void InitializeStaticSystemInfo()
    {
        try
        {
            // Initialize CPU information
            CpuName = GetCpuName();

            // Initialize GPU information
            DetectGpuType();
            GpuName = GetGpuName();

            // Find fan speed paths and cache them
            FindSystemPaths();

            // Update GPU driver info on UI thread
            var gpuDriver = GetGpuDriverVersion();

            // Initialize temperature graph
            InitializeTemperatureGraph();

            Dispatcher.UIThread.Post(() => { GpuDriver.Text = gpuDriver; });

            // Get OS information
            OsVersion = GetOsVersion();
            KernelVersion = GetKernelVersion();

            // Get RAM information
            RamTotal = GetTotalRam();

            // Check if system has a battery and find its directory
            CheckForBattery();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during initialization: {ex.Message}");
        }
    }

    private string GetCpuName()
    {
        try
        {
            var cpuInfo = File.ReadAllText("/proc/cpuinfo");
            var modelNameMatch = Regex.Match(cpuInfo, @"model name\s+:\s+(.+)");
            if (modelNameMatch.Success) return modelNameMatch.Groups[1].Value.Trim();
            return "Unknown CPU";
        }
        catch
        {
            return "CPU Information Unavailable";
        }
    }

    private void DetectGpuType()
    {
        try
        {
            // Check for NVIDIA GPU
            if (Directory.Exists("/sys/class/drm/card0/device/driver/module/nvidia") ||
                RunCommand("lspci", "").Contains("NVIDIA"))
            {
                _gpuType = GpuType.Nvidia;
                return;
            }

            // Check for AMD GPU
            if (Directory.Exists("/sys/class/drm/card0/device/driver/module/amdgpu") ||
                RunCommand("lspci", "").Contains("AMD") ||
                RunCommand("lspci", "").Contains("ATI"))
            {
                _gpuType = GpuType.Amd;
                return;
            }

            // Default to Intel if not NVIDIA or AMD
            if (RunCommand("lspci", "").Contains("Intel"))
            {
                _gpuType = GpuType.Intel;
                return;
            }

            _gpuType = GpuType.Unknown;
        }
        catch
        {
            _gpuType = GpuType.Unknown;
        }
    }

    private string GetGpuName()
    {
        try
        {
            switch (_gpuType)
            {
                case GpuType.Nvidia:
                    return GetNvidiaGpuName();
                case GpuType.Amd:
                    return GetAmdGpuName();
                case GpuType.Intel:
                    return GetIntelGpuName();
                default:
                    return GetFallbackGpuName();
            }
        }
        catch
        {
            return "GPU Information Unavailable";
        }
    }

    private string GetNvidiaGpuName()
    {
        // Try nvidia-smi first (most reliable)
        var nvidiaSmiOutput = RunCommand("nvidia-smi", "--query-gpu=name --format=csv,noheader");
        if (!string.IsNullOrWhiteSpace(nvidiaSmiOutput)) return nvidiaSmiOutput.Trim();

        // Fallback to lspci if nvidia-smi fails
        var lspciOutput = RunCommand("lspci", "-vmm");
        var match = Regex.Match(lspciOutput, @"Device:\s+(.+?)(?:\s*\[|\(|$)");
        if (match.Success)
        {
            var rawName = match.Groups[1].Value.Trim();
            return Regex.Replace(rawName, @"\b(G[0-9]{2}|AD[0-9]{3}[A-Z]?)\b", "").Trim(); // Remove chip codes
        }

        return "NVIDIA GPU (Unknown Model)";
    }

    private string GetAmdGpuName()
    {
        // Try ROCm-SMI if available
        var rocmOutput = RunCommand("rocm-smi", "--showproductname");
        if (!string.IsNullOrWhiteSpace(rocmOutput))
        {
            var match = Regex.Match(rocmOutput, @"Product Name:\s+(.+)");
            if (match.Success)
                return match.Groups[1].Value.Trim();
        }

        // Fallback to glxinfo
        var glxOutput = RunCommand("glxinfo", "-B");
        var glxMatch = Regex.Match(glxOutput, @"OpenGL renderer string:\s+(.+)");
        if (glxMatch.Success)
        {
            var renderer = glxMatch.Groups[1].Value;
            return Regex.Replace(renderer, @"(\(.*?\)|LLVM.*|DRM.*)", "").Trim(); // Clean up extra info
        }

        // Fallback to lspci
        var lspciOutput = RunCommand("lspci", "-vmm");
        var lspciMatch = Regex.Match(lspciOutput, @"Device:\s+(.+?)(?:\s*\[|\(|$)");
        if (lspciMatch.Success)
        {
            var rawName = lspciMatch.Groups[1].Value.Trim();
            return Regex.Replace(rawName, @"\b(R[0-9]{3}|GFX[0-9]{3})\b", "").Trim(); // Remove chip codes
        }

        return "AMD GPU (Unknown Model)";
    }

    private string GetIntelGpuName()
    {
        // Try intel_gpu_top if available
        var intelOutput = RunCommand("intel_gpu_top", "-o -");
        if (!string.IsNullOrWhiteSpace(intelOutput))
        {
            var match = Regex.Match(intelOutput, @"GPU:\s+(.+)");
            if (match.Success)
                return match.Groups[1].Value.Trim();
        }

        // Fallback to lspci
        var lspciOutput = RunCommand("lspci", "-vmm");
        var lspciMatch = Regex.Match(lspciOutput, @"Device:\s+(.+?)(?:\s*\[|\(|$)");
        if (lspciMatch.Success)
        {
            var rawName = lspciMatch.Groups[1].Value.Trim();
            return Regex.Replace(rawName, @"\b(Alder Lake|Raptor Lake|Xe)\b", "").Trim(); // Remove chipset names
        }

        return "Intel Graphics (Unknown Model)";
    }

    private string GetFallbackGpuName()
    {
        var lspciOutput = RunCommand("lspci", "-vmm");
        var match = Regex.Match(lspciOutput, @"Device:\s+(.+?)(?:\s*\[|\(|$)");
        return match.Success ? match.Groups[1].Value.Trim() : "Unknown GPU";
    }

    private string GetGpuDriverVersion()
    {
        try
        {
            switch (_gpuType)
            {
                case GpuType.Nvidia:
                    var nvidiaOutput = RunCommand("nvidia-smi", "--query-gpu=driver_version --format=csv,noheader");
                    if (!string.IsNullOrWhiteSpace(nvidiaOutput)) return nvidiaOutput.Trim();
                    break;

                case GpuType.Amd:
                    // Try to get AMD driver version
                    var amdOutput = RunCommand("glxinfo", "| grep \"OpenGL version\"");
                    var amdMatch = Regex.Match(amdOutput, @"OpenGL version.*?(\d+\.\d+\.\d+)");
                    if (amdMatch.Success) return amdMatch.Groups[1].Value;
                    break;

                case GpuType.Intel:
                    // Try to get Intel driver version
                    var intelOutput = RunCommand("glxinfo", "| grep \"OpenGL version\"");
                    var intelMatch = Regex.Match(intelOutput, @"OpenGL version.*?(\d+\.\d+\.\d+)");
                    if (intelMatch.Success) return intelMatch.Groups[1].Value;
                    break;
            }

            // Fallback to generic driver version from glxinfo
            var glxOutput = RunCommand("glxinfo", "| grep \"OpenGL version\"");
            var match = Regex.Match(glxOutput, @"OpenGL version.*?(\d+\.\d+\.\d+)");
            if (match.Success) return match.Groups[1].Value;

            return "Unknown Driver";
        }
        catch
        {
            return "Driver Information Unavailable";
        }
    }

    private string GetOsVersion()
    {
        try
        {
            if (File.Exists("/etc/os-release"))
            {
                var osRelease = File.ReadAllText("/etc/os-release");
                var prettyNameMatch = Regex.Match(osRelease, @"PRETTY_NAME=""(.+?)""");
                if (prettyNameMatch.Success) return prettyNameMatch.Groups[1].Value;
            }

            // Fallback
            var lsbOutput = RunCommand("lsb_release", "-d");
            var lsbMatch = Regex.Match(lsbOutput, @"Description:\s+(.+)");
            if (lsbMatch.Success) return lsbMatch.Groups[1].Value;

            return "Unknown Linux Distribution";
        }
        catch
        {
            return "OS Information Unavailable";
        }
    }

    private string GetKernelVersion()
    {
        try
        {
            var output = RunCommand("uname", "-r");
            return output.Trim();
        }
        catch
        {
            return "Kernel Information Unavailable";
        }
    }

    private string GetTotalRam()
    {
        try
        {
            var memInfo = File.ReadAllText("/proc/meminfo");
            var match = Regex.Match(memInfo, @"MemTotal:\s+(\d+) kB");
            if (match.Success)
            {
                var kbytes = long.Parse(match.Groups[1].Value);
                var gbytes = kbytes / (1024.0 * 1024.0);
                return $"{gbytes:0} GB";
            }

            return "Unknown";
        }
        catch
        {
            return "RAM Information Unavailable";
        }
    }

    private void CheckForBattery()
    {
        try
        {
            if (!Directory.Exists("/sys/class/power_supply"))
            {
                HasBattery = false;
                return;
            }

            var batteryDirs = Directory.GetDirectories("/sys/class/power_supply")
                .Where(dir => File.Exists(Path.Combine(dir, "type")) &&
                              File.ReadAllText(Path.Combine(dir, "type")).Trim() == "Battery")
                .ToList();

            HasBattery = batteryDirs.Any();

            if (HasBattery)
            {
                _batteryDir = batteryDirs.First();

                // Cache battery-related paths
                if (File.Exists(Path.Combine(_batteryDir, "energy_now")))
                    _systemInfoPaths["energy_now"] = Path.Combine(_batteryDir, "energy_now");
                else if (File.Exists(Path.Combine(_batteryDir, "charge_now")))
                    _systemInfoPaths["energy_now"] = Path.Combine(_batteryDir, "charge_now");

                if (File.Exists(Path.Combine(_batteryDir, "power_now")))
                    _systemInfoPaths["power_now"] = Path.Combine(_batteryDir, "power_now");
                else if (File.Exists(Path.Combine(_batteryDir, "current_now")))
                    _systemInfoPaths["power_now"] = Path.Combine(_batteryDir, "current_now");

                if (File.Exists(Path.Combine(_batteryDir, "energy_full")))
                    _systemInfoPaths["energy_full"] = Path.Combine(_batteryDir, "energy_full");
                else if (File.Exists(Path.Combine(_batteryDir, "charge_full")))
                    _systemInfoPaths["energy_full"] = Path.Combine(_batteryDir, "charge_full");

                _systemInfoPaths["capacity"] = Path.Combine(_batteryDir, "capacity");
                _systemInfoPaths["status"] = Path.Combine(_batteryDir, "status");

                foreach (var kind in new[] { "energy", "charge" })
                {
                    var full = Path.Combine(_batteryDir, kind + "_full");
                    var design = Path.Combine(_batteryDir, kind + "_full_design");
                    if (!File.Exists(full) || !File.Exists(design)) continue;
                    if (long.TryParse(File.ReadAllText(full), out var now) &&
                        long.TryParse(File.ReadAllText(design), out var original) && original > 0)
                        BatteryHealth = $"{100.0 * now / original:0}%";
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            HasBattery = false;
            Console.WriteLine($"Error checking battery: {ex.Message}");
        }
    }

    /// <summary>Seconds of history to show, 0 for everything since the computer started</summary>
    public int HistorySeconds { get; private set; }

    public event EventHandler? HistoryRangeChanged;

    private void HistoryRange_OnClick(object? sender, RoutedEventArgs e)
    {
        HistorySeconds = sender == LastQuarterButton ? 15 * 60 : sender == LastHourButton ? 60 * 60 : 0;
        HistoryRangeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Stop reading the sensors; the window is closing</summary>
    public void Stop()
    {
        _refreshTimer.Stop();
    }

    public void ShowHistory(TemperatureHistory history)
    {
        var boot = DateTime.Now.AddSeconds(-history.Now);
        var cpu = new List<DateTimePoint>();
        var gpu = new List<DateTimePoint>();
        double? previous = null;
        foreach (var sample in history.Samples)
        {
            if (sample is not [{ } seconds, _, _]) continue;
            // Leave a gap where the laptop was asleep
            if (seconds - previous > Math.Max(30, history.Interval * 2.5))
            {
                cpu.Add(new DateTimePoint(boot.AddSeconds(seconds - 1), null));
                gpu.Add(new DateTimePoint(boot.AddSeconds(seconds - 1), null));
            }

            cpu.Add(new DateTimePoint(boot.AddSeconds(seconds), sample[1]));
            gpu.Add(new DateTimePoint(boot.AddSeconds(seconds), sample[2]));
            previous = seconds;
        }

        _cpuTempSeries.Values = cpu;
        _gpuTempSeries.Values = gpu;

        var now = DateTime.Now;
        var start = HistorySeconds == 0 ? boot : now.AddSeconds(-Math.Min(HistorySeconds, history.Now));
        _timeAxis.MinLimit = start.Ticks;
        _timeAxis.MaxLimit = now.Ticks;
        _timeAxis.CustomSeparators = RoundTimes(start, now).Select(time => (double)time.Ticks);
        _timeAxis.Labeler = value =>
            value < 0 || value > DateTime.MaxValue.Ticks
                ? ""
                : new DateTime((long)value).ToString(now - start > TimeSpan.FromDays(1) ? "ddd HH:mm" : "HH:mm",
                    CultureInfo.InvariantCulture);
        HistoryTitle.Text = HistorySeconds == 0
            ? boot.Date == now.Date
                ? $"Temperature since {boot:HH:mm}"
                : $"Temperature since {boot.ToString("d MMMM HH:mm", CultureInfo.InvariantCulture)}"
            : "Temperature";
    }

    /// <summary>At most eight round clock times between two moments</summary>
    private static IEnumerable<DateTime> RoundTimes(DateTime start, DateTime end)
    {
        int[] steps = [1, 2, 5, 10, 15, 30, 60, 120, 180, 360, 720, 1440];
        var minutes = (end - start).TotalMinutes;
        var step = steps.FirstOrDefault(s => minutes / s <= 8, 2880);
        for (var time = start.Date; time <= end; time = time.AddMinutes(step))
            if (time >= start)
                yield return time;
    }

    private static LineSeries<DateTimePoint> TemperatureSeries(string name, string color)
    {
        return new LineSeries<DateTimePoint>
        {
            Name = name,
            Stroke = new SolidColorPaint(SKColor.Parse(color)) { StrokeThickness = 2 },
            Fill = null,
            GeometrySize = 0,
            LineSmoothness = 0,
            XToolTipLabelFormatter = point => point.Model?.DateTime.ToString("HH:mm") ?? "",
            YToolTipLabelFormatter = point => $"{point.Coordinate.PrimaryValue:0}°C"
        };
    }

    private void InitializeTemperatureGraph()
    {
        _cpuTempSeries = TemperatureSeries("Processor", "#5AA9E6");
        _gpuTempSeries = TemperatureSeries("Graphics", "#8FCB6B");
        _timeAxis = new Axis
        {
            LabelsPaint = new SolidColorPaint(SKColor.Parse("#A3A3AC")),
            TextSize = 12,
            UnitWidth = TimeSpan.FromSeconds(1).Ticks
        };

        TemperatureChart.AnimationsSpeed = TimeSpan.Zero;
        TemperatureChart.Series = new ISeries[] { _cpuTempSeries, _gpuTempSeries };
        TemperatureChart.XAxes = new[] { _timeAxis };
        TemperatureChart.YAxes = new[]
        {
            new Axis
            {
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#A3A3AC")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#2C2C31")),
                TextSize = 12,
                MinStep = 5,
                Labeler = value => $"{value:0}°"
            }
        };
    }

    private double GetCpuUsage()
    {
        try
        {
            var statBefore = File.ReadAllText("/proc/stat");
            var matchBefore = Regex.Match(statBefore, @"^cpu\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)");

            if (matchBefore.Success)
            {
                var user1 = long.Parse(matchBefore.Groups[1].Value);
                var nice1 = long.Parse(matchBefore.Groups[2].Value);
                var system1 = long.Parse(matchBefore.Groups[3].Value);
                var idle1 = long.Parse(matchBefore.Groups[4].Value);

                // Small sleep to measure difference
                Thread.Sleep(100);

                var statAfter = File.ReadAllText("/proc/stat");
                var matchAfter = Regex.Match(statAfter, @"^cpu\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)");

                if (matchAfter.Success)
                {
                    var user2 = long.Parse(matchAfter.Groups[1].Value);
                    var nice2 = long.Parse(matchAfter.Groups[2].Value);
                    var system2 = long.Parse(matchAfter.Groups[3].Value);
                    var idle2 = long.Parse(matchAfter.Groups[4].Value);

                    var totalBefore = user1 + nice1 + system1 + idle1;
                    var totalAfter = user2 + nice2 + system2 + idle2;
                    var totalDelta = totalAfter - totalBefore;
                    var idleDelta = idle2 - idle1;

                    var cpuUsage = (1.0 - idleDelta / (double)totalDelta) * 100.0;
                    return Math.Round(cpuUsage, 1);
                }
            }

            return 0;
        }
        catch
        {
            return 0;
        }
    }

    private double GetCpuTemperature()
    {
        try
        {
            // Check for multiple temperature files from hwmon6
            if (_systemInfoPaths.ContainsKey("cpu_temp_files"))
            {
                var tempFiles = _systemInfoPaths["cpu_temp_files"].Split(',');
                if (tempFiles.Length > 0)
                {
                    double tempSum = 0;
                    var validReadings = 0;

                    foreach (var tempFile in tempFiles)
                        if (File.Exists(tempFile))
                        {
                            var temperatureStr = File.ReadAllText(tempFile).Trim();
                            if (int.TryParse(temperatureStr, out var tempValue))
                            {
                                // Temperature is often reported in millidegrees C
                                tempSum += tempValue / 1000.0;
                                validReadings++;
                            }
                        }

                    if (validReadings > 0)
                        // Calculate average temperature
                        return Math.Round(tempSum / validReadings, 1);
                }
            }

            // Fallback to single temperature file if available
            if (_systemInfoPaths.ContainsKey("cpu_temp") && File.Exists(_systemInfoPaths["cpu_temp"]))
            {
                var temperatureStr = File.ReadAllText(_systemInfoPaths["cpu_temp"]).Trim();
                if (int.TryParse(temperatureStr, out var tempValue))
                {
                    // Temperature is often reported in millidegrees C
                    var tempC = tempValue / 1000.0;
                    return Math.Round(tempC, 1);
                }
            }

            // Fallback to lm-sensors if available
            var output = RunCommand("sensors", "");
            var match = Regex.Match(output, @"Package id \d+:\s+\+?(\d+\.\d+)°C");
            if (match.Success)
                if (double.TryParse(match.Groups[1].Value, out var tempC))
                    return Math.Round(tempC, 1);

            // Couldn't get temperature
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error getting CPU temperature: {ex.Message}");
            return 0;
        }
    }

    private double GetRamUsage()
    {
        try
        {
            var memInfo = File.ReadAllText("/proc/meminfo");

            var totalMatch = Regex.Match(memInfo, @"MemTotal:\s+(\d+) kB");
            var availableMatch = Regex.Match(memInfo, @"MemAvailable:\s+(\d+) kB");

            if (totalMatch.Success && availableMatch.Success)
            {
                var totalKb = long.Parse(totalMatch.Groups[1].Value);
                var availableKb = long.Parse(availableMatch.Groups[1].Value);
                var usedKb = totalKb - availableKb;

                var usagePercentage = usedKb / (double)totalKb * 100.0;
                return Math.Round(usagePercentage, 1);
            }

            return 0;
        }
        catch
        {
            return 0;
        }
    }

    private (double temperature, double usage) GetGpuMetrics()
    {
        try
        {
            switch (_gpuType)
            {
                case GpuType.Nvidia:
                    return GetNvidiaGpuMetrics();
                case GpuType.Amd:
                    return GetAmdGpuMetrics();
                case GpuType.Intel:
                    return GetIntelGpuMetrics();
                default:
                    return (0, 0);
            }
        }
        catch
        {
            return (0, 0);
        }
    }

    private (double temperature, double usage) GetNvidiaGpuMetrics()
    {
        try
        {
            // nvidia-smi would wake a sleeping card and drain the battery
            if (_systemInfoPaths.TryGetValue("nvidia_status", out var statusFile) &&
                File.ReadAllText(statusFile).Trim() == "suspended")
                return (ReadAcerGpuTemperature(), 0);

            var values = RunCommand("nvidia-smi",
                "--query-gpu=temperature.gpu,utilization.gpu --format=csv,noheader,nounits").Split(',');
            if (values.Length < 2) return (0, 0);
            double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var temp);
            double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var usage);
            return (temp, usage);
        }
        catch
        {
            return (0, 0);
        }
    }

    private double ReadAcerGpuTemperature()
    {
        return _systemInfoPaths.TryGetValue("acer_gpu_temp", out var file) &&
               int.TryParse(File.ReadAllText(file).Trim(), out var value)
            ? value / 1000.0
            : 0;
    }

    private (double temperature, double usage) GetAmdGpuMetrics()
    {
        try
        {
            double temp = 0;
            double usage = 0;

            // Use cached GPU temp path if available
            if (_systemInfoPaths.ContainsKey("gpu_temp") && File.Exists(_systemInfoPaths["gpu_temp"]))
            {
                var tempStr = File.ReadAllText(_systemInfoPaths["gpu_temp"]);
                if (int.TryParse(tempStr.Trim(), out var tempValue))
                    temp = tempValue / 1000.0; // Convert from milliCelsius to Celsius
            }

            // Use cached GPU usage path if available
            if (_systemInfoPaths.ContainsKey("gpu_usage") && File.Exists(_systemInfoPaths["gpu_usage"]))
            {
                var usageStr = File.ReadAllText(_systemInfoPaths["gpu_usage"]);
                if (int.TryParse(usageStr.Trim(), out var usageValue)) usage = usageValue;
            }

            // If we couldn't get values from cached paths, try radeontop
            if (temp == 0 || usage == 0)
            {
                var radeontopOutput = RunCommand("radeontop", "-d- -l1");
                var tempMatch = Regex.Match(radeontopOutput, @"Temperature:\s+(\d+)");
                var usageMatch = Regex.Match(radeontopOutput, @"GPU\s+(\d+)%");

                if (tempMatch.Success && temp == 0)
                    if (double.TryParse(tempMatch.Groups[1].Value, out var tempValue))
                        temp = tempValue;

                if (usageMatch.Success && usage == 0)
                    if (double.TryParse(usageMatch.Groups[1].Value, out var usageValue))
                        usage = usageValue;
            }

            return (temp, usage);
        }
        catch
        {
            return (0, 0);
        }
    }

    private (double temperature, double usage) GetIntelGpuMetrics()
    {
        try
        {
            double temp = 0;
            double usage = 0;

            // Use cached GPU temp path if available
            if (_systemInfoPaths.ContainsKey("gpu_temp") && File.Exists(_systemInfoPaths["gpu_temp"]))
            {
                var tempStr = File.ReadAllText(_systemInfoPaths["gpu_temp"]);
                if (int.TryParse(tempStr.Trim(), out var tempValue))
                    temp = tempValue / 1000.0; // Convert from milliCelsius to Celsius
            }

            // For usage, we might be able to use the intel_gpu_top tool
            var intelOutput = RunCommand("intel_gpu_top", "-o -");
            var match = Regex.Match(intelOutput, @"Render/3D.*?(\d+)%");
            if (match.Success)
                if (double.TryParse(match.Groups[1].Value, out var usageValue))
                    usage = usageValue;

            return (temp, usage);
        }
        catch
        {
            return (0, 0);
        }
    }

    private void FindSystemPaths()
    {
        try
        {
            foreach (var device in Directory.GetDirectories("/sys/bus/pci/devices"))
                if (File.ReadAllText(Path.Combine(device, "vendor")).Trim() == "0x10de" &&
                    File.ReadAllText(Path.Combine(device, "class")).StartsWith("0x03"))
                    _systemInfoPaths["nvidia_status"] = Path.Combine(device, "power", "runtime_status");

            foreach (var dir in Directory.GetDirectories("/sys/class/hwmon"))
                if (File.Exists(Path.Combine(dir, "temp2_input")) &&
                    File.ReadAllText(Path.Combine(dir, "name")).Trim() == "acer")
                    _systemInfoPaths["acer_gpu_temp"] = Path.Combine(dir, "temp2_input");

            // The numbers of the hwmon folders change between boots, so go by the driver name first
            foreach (var dir in Directory.GetDirectories("/sys/class/hwmon"))
            {
                var nameFile = Path.Combine(dir, "name");
                var temp = Path.Combine(dir, "temp1_input");
                if (File.Exists(nameFile) && File.Exists(temp) &&
                    File.ReadAllText(nameFile).Trim() is "k10temp" or "zenpower" or "coretemp")
                {
                    _systemInfoPaths["cpu_temp"] = temp;
                    break;
                }
            }

            // Otherwise collect all temperature files of a sensor with one per core
            string[] hwmonPaths =
            [
                "/sys/class/hwmon/hwmon5", "/sys/class/hwmon/hwmon6", "/sys/class/hwmon/hwmon7",
                "/sys/class/hwmon/hwmon8"
            ];
            foreach (var hwmonPath in hwmonPaths)
                if (!_systemInfoPaths.ContainsKey("cpu_temp") && Directory.Exists(hwmonPath))
                {
                    var tempFiles = Directory.GetFiles(hwmonPath, "temp*_input");
                    if (tempFiles.Length > 3)
                    {
                        // Store all temperature files in a list
                        _systemInfoPaths["cpu_temp_files"] = string.Join(",", tempFiles);
                        Console.WriteLine(
                            $"Found CPU Reporting Temps at {_systemInfoPaths["cpu_temp_files"].Split(',').Length} Cores, using their Avg ({hwmonPath})");
                        return;
                    }
                }

            // Fallback to other possible paths if hwmon6 doesn't have temperature files
            string[] possibleCpuTempPaths =
            {
                "/sys/class/hwmon/hwmon1/temp1_input",
                "/sys/class/thermal/thermal_zone0/temp",
                "/sys/devices/platform/coretemp.0/hwmon/hwmon1/temp1_input"
            };


            foreach (var pathPattern in possibleCpuTempPaths)
                if (!_systemInfoPaths.ContainsKey("cpu_temp") && Directory.Exists(Path.GetDirectoryName(pathPattern) ?? string.Empty))
                {
                    var files = Directory.GetFiles(Path.GetDirectoryName(pathPattern) ?? string.Empty,
                        Path.GetFileName(pathPattern));
                    if (files.Length > 0)
                    {
                        _systemInfoPaths["cpu_temp"] = files[0];
                        break;
                    }
                }

            Console.WriteLine(
                $"Found CPU Reporting Temp at {_systemInfoPaths["cpu_temp"].Split(',').Length} Core");

            // Find fan speed paths
            FindFanSpeedPaths();

            // Find GPU temperature path based on GPU type
            switch (_gpuType)
            {
                case GpuType.Nvidia:
                    // Nvidia uses nvidia-smi command
                    break;
                case GpuType.Amd:
                    string[] possibleAmdGpuTempPaths =
                    {
                        "/sys/class/drm/card0/device/hwmon/hwmon*/temp1_input",
                        "/sys/class/hwmon/hwmon*/temp1_input"
                    };
                    foreach (var pathPattern in possibleAmdGpuTempPaths)
                        if (Directory.Exists(Path.GetDirectoryName(pathPattern) ?? string.Empty))
                        {
                            var files = Directory.GetFiles(
                                Path.GetDirectoryName(pathPattern) ?? string.Empty,
                                Path.GetFileName(pathPattern).Replace("*", "").Replace("?", ""),
                                SearchOption.AllDirectories);
                            if (files.Length > 0)
                            {
                                _systemInfoPaths["gpu_temp"] = files[0];
                                break;
                            }
                        }

                    break;
                case GpuType.Intel:
                    string[] possibleIntelGpuTempPaths =
                    {
                        "/sys/class/thermal/thermal_zone*/temp",
                        "/sys/class/hwmon/hwmon*/temp1_input"
                    };
                    foreach (var pathPattern in possibleIntelGpuTempPaths)
                        if (Directory.Exists(Path.GetDirectoryName(pathPattern) ?? string.Empty))
                        {
                            var dirs = Directory.GetDirectories(Path.GetDirectoryName(pathPattern) ?? string.Empty);
                            foreach (var dir in dirs)
                            {
                                var typeFile = Path.Combine(dir, "type");
                                if (File.Exists(typeFile) && File.ReadAllText(typeFile).Contains("gpu"))
                                {
                                    var tempFile = Path.Combine(dir, "temp");
                                    if (File.Exists(tempFile))
                                    {
                                        _systemInfoPaths["gpu_temp"] = tempFile;
                                        break;
                                    }
                                }
                            }
                        }

                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error finding system paths: {ex.Message}");
        }
    }

    private void FindFanSpeedPaths()
    {
        try
        {
            if (_fanPathsSearched)
                return;

            _fanPathsSearched = true;

            // Try to find fan speed readings from hwmon directories
            var hwmonDirs = Directory.GetDirectories("/sys/class/hwmon");

            foreach (var hwmonDir in hwmonDirs)
            {
                // Check if this is a fan device
                var nameFile = Path.Combine(hwmonDir, "name");
                if (File.Exists(nameFile))
                {
                    var deviceName = File.ReadAllText(nameFile).Trim().ToLower();

                    // Look for known Acer fan controller names
                    if (deviceName.Contains("acer") || deviceName.Contains("fan") ||
                        deviceName.Contains("acpi") || deviceName.Contains("thinkpad"))
                    {
                        var fan1File = Path.Combine(hwmonDir, "fan1_input");
                        var fan2File = Path.Combine(hwmonDir, "fan2_input");

                        if (File.Exists(fan1File) && !_systemInfoPaths.ContainsKey("cpu_fan"))
                            _systemInfoPaths["cpu_fan"] = fan1File;

                        if (File.Exists(fan2File) && !_systemInfoPaths.ContainsKey("gpu_fan"))
                            _systemInfoPaths["gpu_fan"] = fan2File;

                        if (_systemInfoPaths.ContainsKey("cpu_fan") && _systemInfoPaths.ContainsKey("gpu_fan"))
                            return; // Found both paths, no need to continue
                    }
                }
            }

            // Check common paths for fan speed information
            string[] possibleCpuFanPaths =
            {
                "/sys/class/hwmon/hwmon*/fan1_input",
                "/sys/devices/platform/asus-nb-wmi/hwmon/hwmon*/fan1_input",
                "/sys/devices/platform/it87.*/hwmon/hwmon*/fan1_input",
                "/sys/devices/platform/nct6775.*/hwmon/hwmon*/fan1_input",
                "/sys/class/hwmon/hwmon*/pwm1",
                "/sys/devices/platform/acer-wmi/fan1_input"
            };

            string[] possibleGpuFanPaths =
            {
                "/sys/class/hwmon/hwmon*/fan2_input",
                "/sys/class/drm/card0/device/hwmon/hwmon*/fan1_input",
                "/sys/devices/platform/it87.*/hwmon/hwmon*/fan2_input",
                "/sys/devices/platform/nct6775.*/hwmon/hwmon*/fan2_input",
                "/sys/class/hwmon/hwmon*/pwm2",
                "/sys/devices/platform/acer-wmi/fan2_input"
            };

            // Also check Acer-specific locations
            string[] possibleAcerMultiValuePaths =
            {
                "/sys/devices/platform/acer-wmi/fan_speed",
                "/proc/acpi/acer-wmi/fans"
            };

            // Check for multi-value Acer fan files
            foreach (var path in possibleAcerMultiValuePaths)
                if (File.Exists(path))
                {
                    // Check if this is a multi-value file
                    var content = File.ReadAllText(path).Trim();
                    if (content.Contains("CPU") || content.Contains("GPU"))
                    {
                        // This is a special file with both readings
                        _systemInfoPaths["cpu_fan_special"] =
                            path + "#CPU"; // Special marker to indicate parsing needed
                        _systemInfoPaths["gpu_fan_special"] = path + "#GPU";
                        return;
                    }
                }

            // Find CPU fan speed path
            if (!_systemInfoPaths.ContainsKey("cpu_fan"))
                foreach (var pathPattern in possibleCpuFanPaths)
                {
                    var baseDir = Path.GetDirectoryName(pathPattern);
                    if (baseDir == null || !Directory.Exists(baseDir)) continue;


                    foreach (var hwmonDir in hwmonDirs)
                    {
                        var fanFile = Path.Combine(hwmonDir, Path.GetFileName(pathPattern).Replace("*", ""));
                        if (File.Exists(fanFile))
                        {
                            _systemInfoPaths["cpu_fan"] = fanFile;
                            break;
                        }
                    }

                    if (_systemInfoPaths.ContainsKey("cpu_fan")) break;
                }

            // Find GPU fan speed path
            if (!_systemInfoPaths.ContainsKey("gpu_fan"))
                foreach (var pathPattern in possibleGpuFanPaths)
                {
                    var baseDir = Path.GetDirectoryName(pathPattern);
                    if (baseDir == null || !Directory.Exists(baseDir)) continue;

                    foreach (var hwmonDir in hwmonDirs)
                    {
                        var fanFile = Path.Combine(hwmonDir, Path.GetFileName(pathPattern).Replace("*", ""));
                        if (File.Exists(fanFile))
                        {
                            _systemInfoPaths["gpu_fan"] = fanFile;
                            break;
                        }
                    }

                    if (_systemInfoPaths.ContainsKey("gpu_fan")) break;
                }

            // Search for wildcard paths using the original method as fallback
            if (!_systemInfoPaths.ContainsKey("cpu_fan") || !_systemInfoPaths.ContainsKey("gpu_fan"))
            {
                string[] wildcardPaths =
                {
                    "/sys/class/hwmon/hwmon*/fan1_input",
                    "/sys/class/hwmon/hwmon*/fan2_input"
                };

                foreach (var pathPattern in wildcardPaths)
                {
                    var dir = Path.GetDirectoryName(pathPattern) ?? string.Empty;
                    var pattern = Path.GetFileName(pathPattern).Replace("*", "").Replace("?", "");

                    if (Directory.Exists(dir))
                    {
                        var matchingFiles = Directory.GetFiles(dir, pattern, SearchOption.AllDirectories);

                        foreach (var file in matchingFiles)
                            try
                            {
                                // Make sure the file actually contains a number
                                var content = File.ReadAllText(file).Trim();
                                if (int.TryParse(content, out _))
                                {
                                    if (!_systemInfoPaths.ContainsKey("cpu_fan"))
                                    {
                                        _systemInfoPaths["cpu_fan"] = file;
                                    }
                                    else if (!_systemInfoPaths.ContainsKey("gpu_fan"))
                                    {
                                        _systemInfoPaths["gpu_fan"] = file;
                                        break;
                                    }
                                }
                            }
                            catch
                            {
                                /* Continue if this file fails */
                            }

                        if (_systemInfoPaths.ContainsKey("cpu_fan") && _systemInfoPaths.ContainsKey("gpu_fan"))
                            break;
                    }
                }
            }

            // For NVIDIA GPUs, if we couldn't find a path, try detecting with nvidia-smi
            if (_gpuType == GpuType.Nvidia && !_systemInfoPaths.ContainsKey("gpu_fan"))
            {
                var nvidiaSmiOutput = RunCommand("nvidia-smi", "--query-gpu=fan.speed --format=csv,noheader");
                if (!string.IsNullOrWhiteSpace(nvidiaSmiOutput) && nvidiaSmiOutput.Contains("%"))
                    // Mark that we're using nvidia-smi for fan speed (special case)
                    _systemInfoPaths["gpu_fan_nvidia_smi"] = "true";
            }

            // For AMD GPUs, if we couldn't find a path, try with rocm-smi
            if (_gpuType == GpuType.Amd && !_systemInfoPaths.ContainsKey("gpu_fan"))
            {
                var rocmSmiOutput = RunCommand("rocm-smi", "--showfan");
                if (!string.IsNullOrWhiteSpace(rocmSmiOutput) && rocmSmiOutput.Contains("Fan Speed (%)"))
                    // Mark that we're using rocm-smi for fan speed (special case)
                    _systemInfoPaths["gpu_fan_rocm_smi"] = "true";
            }

            // If still no paths found, we'll fallback to sensors command
            if (!_systemInfoPaths.ContainsKey("cpu_fan"))
                _systemInfoPaths["cpu_fan_sensors"] = "sensors#fan1"; // Special marker for sensors command

            if (!_systemInfoPaths.ContainsKey("gpu_fan"))
                _systemInfoPaths["gpu_fan_sensors"] = "sensors#fan2"; // Special marker for sensors command
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error finding fan speed paths: {ex.Message}");
            _fanPathsSearched = true;
        }
    }

    private (int cpuFan, int gpuFan) GetFanSpeeds()
    {
        try
        {
            // If paths haven't been searched yet, find them
            if (!_fanPathsSearched) FindFanSpeedPaths();

            var cpuFanSpeed = 0;
            var gpuFanSpeed = 0;

            // Read CPU fan speed
            if (_systemInfoPaths.ContainsKey("cpu_fan") && File.Exists(_systemInfoPaths["cpu_fan"]))
            {
                var content = File.ReadAllText(_systemInfoPaths["cpu_fan"]).Trim();
                if (int.TryParse(content, out var speed))
                    cpuFanSpeed = speed;
            }
            else if (_systemInfoPaths.ContainsKey("cpu_fan_special"))
            {
                // This is a special case where the file contains labeled values
                var specialPath = _systemInfoPaths["cpu_fan_special"];
                var actualPath = specialPath.Split('#')[0];
                var content = File.ReadAllText(actualPath).Trim();
                var match = Regex.Match(content, @"CPU:?\s*(\d+)");
                if (match.Success) cpuFanSpeed = int.Parse(match.Groups[1].Value);
            }
            else if (_systemInfoPaths.ContainsKey("cpu_fan_sensors"))
            {
                // Use sensors command for fan readings
                var sensorsOutput = RunCommand("sensors", "");

                // Parse based on fan number
                var fanPattern = _systemInfoPaths["cpu_fan_sensors"].EndsWith("fan1")
                    ? @"fan1:\s+(\d+) RPM"
                    : @"fan\d+:\s+(\d+) RPM";

                var match = Regex.Match(sensorsOutput, fanPattern);
                if (match.Success) cpuFanSpeed = int.Parse(match.Groups[1].Value);
            }

            // Read GPU fan speed
            if (_systemInfoPaths.ContainsKey("gpu_fan") && File.Exists(_systemInfoPaths["gpu_fan"]))
            {
                var content = File.ReadAllText(_systemInfoPaths["gpu_fan"]).Trim();
                if (int.TryParse(content, out var speed))
                    gpuFanSpeed = speed;
            }
            else if (_systemInfoPaths.ContainsKey("gpu_fan_special"))
            {
                // This is a special case where the file contains labeled values
                var specialPath = _systemInfoPaths["gpu_fan_special"];
                var actualPath = specialPath.Split('#')[0];
                var content = File.ReadAllText(actualPath).Trim();
                var match = Regex.Match(content, @"GPU:?\s*(\d+)");
                if (match.Success) gpuFanSpeed = int.Parse(match.Groups[1].Value);
            }
            else if (_systemInfoPaths.ContainsKey("gpu_fan_sensors"))
            {
                // Use sensors command for fan readings
                var sensorsOutput = RunCommand("sensors", "");

                // Parse based on fan number
                var fanPattern = _systemInfoPaths["gpu_fan_sensors"].EndsWith("fan2")
                    ? @"fan2:\s+(\d+) RPM"
                    : @"fan\d+:\s+(\d+) RPM";

                var matches = Regex.Matches(sensorsOutput, fanPattern);
                if (matches.Count >= 2)
                    gpuFanSpeed = int.Parse(matches[1].Groups[1].Value);
                else if (matches.Count == 1 && _systemInfoPaths["gpu_fan_sensors"].EndsWith("fan2"))
                    gpuFanSpeed = int.Parse(matches[0].Groups[1].Value);
            }
            else if (_systemInfoPaths.ContainsKey("gpu_fan_nvidia_smi"))
            {
                var nvidiaSmiOutput = RunCommand("nvidia-smi", "--query-gpu=fan.speed --format=csv,noheader");
                if (!string.IsNullOrWhiteSpace(nvidiaSmiOutput))
                {
                    var match = Regex.Match(nvidiaSmiOutput, @"(\d+)\s*%");
                    if (match.Success)
                    {
                        // Convert percentage to RPM (approximation)
                        var percentage = int.Parse(match.Groups[1].Value);
                        gpuFanSpeed = percentage * 60; // Rough approximation
                    }
                }
            }
            else if (_systemInfoPaths.ContainsKey("gpu_fan_rocm_smi"))
            {
                var rocmSmiOutput = RunCommand("rocm-smi", "--showfan");
                if (!string.IsNullOrWhiteSpace(rocmSmiOutput))
                {
                    var match = Regex.Match(rocmSmiOutput, @"Fan Speed \(%\)\s*:\s*(\d+)");
                    if (match.Success)
                    {
                        // Convert percentage to RPM (approximation)
                        var percentage = int.Parse(match.Groups[1].Value);
                        gpuFanSpeed = percentage * 60; // Rough approximation
                    }
                }
            }

            return (cpuFanSpeed, gpuFanSpeed);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error in GetFanSpeeds: {ex.Message}");
            return (0, 0);
        }
    }

    private static string FormatHours(double hours)
    {
        if (hours <= 0) return "–";
        var minutes = (int)Math.Round(hours * 60);
        return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
    }

    private (int percentage, string status, double timeRemaining) GetBatteryInfo()
    {
        if (!HasBattery) return (0, "No Battery", 0);

        try
        {
            var percentage = 0;
            var status = "Unknown";
            double timeRemaining = 0;

            // Read from cached paths
            if (_systemInfoPaths.ContainsKey("capacity") && File.Exists(_systemInfoPaths["capacity"]))
            {
                var capacityStr = File.ReadAllText(_systemInfoPaths["capacity"]).Trim();
                if (int.TryParse(capacityStr, out var capacity))
                    percentage = capacity;
            }

            if (_systemInfoPaths.ContainsKey("status") && File.Exists(_systemInfoPaths["status"]))
                status = File.ReadAllText(_systemInfoPaths["status"]).Trim();

            if (_systemInfoPaths.ContainsKey("energy_now") && File.Exists(_systemInfoPaths["energy_now"]) &&
                _systemInfoPaths.ContainsKey("power_now") && File.Exists(_systemInfoPaths["power_now"]) &&
                _systemInfoPaths.ContainsKey("energy_full") && File.Exists(_systemInfoPaths["energy_full"]))
                if (double.TryParse(File.ReadAllText(_systemInfoPaths["energy_now"]).Trim(), out var energyNow) &&
                    double.TryParse(File.ReadAllText(_systemInfoPaths["power_now"]).Trim(), out var powerNow) &&
                    double.TryParse(File.ReadAllText(_systemInfoPaths["energy_full"]).Trim(), out var energyFull))
                    if (powerNow > 0)
                    {
                        if (status == "Discharging")
                            timeRemaining = energyNow / powerNow;
                        else if (status == "Charging")
                            timeRemaining = (energyFull - energyNow) / powerNow;
                    }

            return (percentage, status, timeRemaining);
        }
        catch
        {
            return (0, "Error", 0);
        }
    }

    private string RunCommand(string command, string arguments)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output;
        }
        catch
        {
            return string.Empty;
        }
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private class MetricsData
    {
        public double CpuUsage { get; set; }
        public double CpuTemp { get; set; }
        public double RamUsage { get; set; }
        public double GpuTemp { get; set; }
        public double GpuUsage { get; set; }
        public int BatteryPercentage { get; set; }
        public string BatteryStatus { get; set; } = "Unknown";
        public string BatteryTimeRemaining { get; set; } = "0";
        public int CpuFanSpeedRPM { get; set; }
        public int GpuFanSpeedRPM { get; set; }
    }

    private enum GpuType
    {
        Unknown,
        Nvidia,
        Amd,
        Intel
    }
}