using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MsBox.Avalonia;

namespace DivAcerManagerMax;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const string DefaultEffectColor = "#0078D7";
    private const string DefaultZone1Color = "#4287f5";
    private const string DefaultZone2Color = "#ff5733";
    private const string DefaultZone3Color = "#33ff57";
    private const string DefaultZone4Color = "#ffff01";
    private const int DirectionLeftToRight = 1;
    private const int DirectionRightToLeft = 2;
    private const string AppDataFolderName = "DivAcerManagerMax";
    private const string KeyboardZonePresetFileName = "keyboard-zone-colors.conf";
    private const string KeyboardLightingEffectPresetFileName = "keyboard-lighting-effect.conf";

    private static readonly string AppDataFolderPath =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppDataFolderName
        );

    private static readonly string KeyboardZonePresetPath =
        Path.Combine(AppDataFolderPath, KeyboardZonePresetFileName);

    private static readonly string KeyboardLightingEffectPresetPath =
        Path.Combine(AppDataFolderPath, KeyboardLightingEffectPresetFileName);

    // UI Controls (will be bound via NameScope)
    private Button _applyKeyboardColorsButton;
    private RadioButton _autoFanSpeedRadioButton;
    private ToggleSwitch _backlightTimeoutCheckBox;
    private RadioButton _balancedProfileButton;
    private ToggleSwitch _batteryLimitCheckBox;
    private ToggleSwitch _bootAnimAndSoundCheckBox;
    private TextBlock _calibrationStatusTextBlock;
    public DAMXClient _client;
    private Slider _cpuFanSlider;
    private int _cpuFanSpeed = 50;
    private TextBlock _cpuFanTextBlock;
    private Grid _daemonErrorGrid;
    private TextBlock _daemonVersionText;
    private TextBlock _driverVersionText;
    private Slider _gpuFanSlider;
    private int _gpuFanSpeed = 50;
    private TextBlock _gpuFanTextBlock;
    private TextBlock _guiVersionTextBlock;
    private bool _isCalibrating;
    private bool _isConnected;
    private bool _isManualFanControl;
    private bool _isSettingFanSpeed;
    private int _keyboardBrightness = 100;
    private Slider _keyBrightnessSlider;
    private TextBlock _keyBrightnessText;
    private TextBlock _laptopTypeText;
    private ToggleSwitch _lcdOverrideCheckBox;
    private RadioButton _leftToRightRadioButton;
    private ColorPicker _lightEffectColorPicker;
    private Button _lightingEffectsApplyButton;
    private ComboBox _lightingModeComboBox;
    private int _lightingSpeed = 5;
    private Slider _lightingSpeedSlider;
    private TextBlock _lightSpeedTextBlock;
    private RadioButton _lowPowerProfileButton;
    private RadioButton _manualFanSpeedRadioButton;
    private RadioButton _maxFanSpeedRadioButton;
    private TextBlock _modelNameText;
    private RadioButton _performanceProfileButton;
    private PowerSourceDetection _powerDetection;
    private ToggleSwitch _powerToggleSwitch;
    private RadioButton _quietProfileButton;
    private RadioButton _rightToLeftRadioButton;
    private Button _setManualSpeedButton;
    public DAMXSettings _settings;
    private Button _startCalibrationButton;
    private Button _stopCalibrationButton;
    private TextBlock _supportedFeaturesTextBlock;
    private TextBlock _thermalProfileInfoText;
    private RadioButton _turboProfileButton;
    private ComboBox _usbChargingComboBox;
    private ColorPicker _zone1ColorPicker;
    private ColorPicker _zone2ColorPicker;
    private ColorPicker _zone3ColorPicker;
    private ColorPicker _zone4ColorPicker;
    private DispatcherTimer? _syncTimer;
    private bool _isPolling = false;
    private bool _isInitialized = false;
    private Border _updateBanner;
    private TextBlock _updateText;
    private TextBlock _updateStatusText;
    private TextBlock _powerSourceText;
    private MaterialIcon _powerSourceIcon;
    private RadioButton _curveFanSpeedRadioButton;
    private FanCurveEditor _curveEditor;
    private TextBlock _curveTitle;
    private TextBlock _curveHint;
    private RadioButton _gpuCurveButton;
    private ToggleSwitch _sameCurveSwitch;
    private ToggleSwitch _autostartSwitch;
    private Dashboard _dashboard;
    private List<int[]> _cpuCurve = new();
    private List<int[]> _gpuCurve = new();
    private int _ticksToHistory;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        _client = new DAMXClient();

        BindControls();
        AttachEventHandlers();
        InitializeAsync();
        _ = CheckForUpdatesAsync(false);

        _syncTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1000)
        };
        _syncTimer.Tick += SyncTimer_Tick;
        _syncTimer.Start();

        Dispatcher.UIThread.UnhandledException += OnUnhandledException;

        Closed += (_, _) =>
        {
            // The app may stay in the tray and open a new window later
            _syncTimer.Stop();
            _dashboard.Stop();
            _powerDetection.Dispose();
            _client.Dispose();
            Dispatcher.UIThread.UnhandledException -= OnUnhandledException;
        };
    }

    // A command can fail at any time if the daemon stops. Wait for it instead of crashing.
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Exception is not (InvalidOperationException { Message: DAMXClient.NotConnectedMessage }
            or IOException or SocketException)) return;
        e.Handled = true;
        SetConnected(false);
    }

    public bool IsCalibrating
    {
        get => _isCalibrating;
        set => SetField(ref _isCalibrating, value);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void BindControls()
    {
        var nameScope = this.FindNameScope();

        // Thermal Profile controls
        _lowPowerProfileButton = nameScope.Find<RadioButton>("LowPowerProfileButton");
        _quietProfileButton = nameScope.Find<RadioButton>("QuietProfileButton");
        _balancedProfileButton = nameScope.Find<RadioButton>("BalancedProfileButton");
        _performanceProfileButton = nameScope.Find<RadioButton>("PerformanceProfileButton");
        _turboProfileButton = nameScope.Find<RadioButton>("TurboProfileButton");
        _powerToggleSwitch = nameScope.Find<ToggleSwitch>("PluggedInToggleSwitch");

        // Fan control controls
        _manualFanSpeedRadioButton = nameScope.Find<RadioButton>("ManualFanSpeedRadioButton");
        _maxFanSpeedRadioButton = nameScope.Find<RadioButton>("MaxFanSpeedRadioButton");
        _cpuFanSlider = nameScope.Find<Slider>("CpuFanSlider");
        _gpuFanSlider = nameScope.Find<Slider>("GpuFanSlider");
        _cpuFanTextBlock = nameScope.Find<TextBlock>("CpuFanTextBlock");
        _gpuFanTextBlock = nameScope.Find<TextBlock>("GpuFanTextBlock");
        _setManualSpeedButton = nameScope.Find<Button>("SetManualSpeedButton");
        _autoFanSpeedRadioButton = nameScope.Find<RadioButton>("AutoFanSpeedRadioButton");

        // Battery calibration controls
        _startCalibrationButton = nameScope.Find<Button>("StartCalibrationButton");
        _stopCalibrationButton = nameScope.Find<Button>("StopCalibrationButton");
        _calibrationStatusTextBlock = nameScope.Find<TextBlock>("CalibrationStatusTextBlock");
        _batteryLimitCheckBox = nameScope.Find<ToggleSwitch>("BatteryLimitCheckBox");

        // USB charging controls
        _usbChargingComboBox = nameScope.Find<ComboBox>("UsbChargingComboBox");

        // Keyboard lighting zone controls
        _zone1ColorPicker = nameScope.Find<ColorPicker>("Zone1ColorPicker");
        _zone2ColorPicker = nameScope.Find<ColorPicker>("Zone2ColorPicker");
        _zone3ColorPicker = nameScope.Find<ColorPicker>("Zone3ColorPicker");
        _zone4ColorPicker = nameScope.Find<ColorPicker>("Zone4ColorPicker");
        _keyBrightnessSlider = nameScope.Find<Slider>("KeyBrightnessSlider");
        _keyBrightnessText = nameScope.Find<TextBlock>("KeyBrightnessText");
        _applyKeyboardColorsButton = nameScope.Find<Button>("ApplyKeyboardColorsButton");

        // Lighting effects controls
        _lightingModeComboBox = nameScope.Find<ComboBox>("LightingModeComboBox");
        _lightingSpeedSlider = nameScope.Find<Slider>("LightingSpeedSlider");
        _lightSpeedTextBlock = nameScope.Find<TextBlock>("LightSpeedTextBlock");
        _lightEffectColorPicker = nameScope.Find<ColorPicker>("LightEffectColorPicker");
        _leftToRightRadioButton = nameScope.Find<RadioButton>("LeftToRightRadioButton");
        _rightToLeftRadioButton = nameScope.Find<RadioButton>("RightToLeftRadioButton");
        _lightingEffectsApplyButton = nameScope.Find<Button>("LightingEffectsApplyButton");

        // System settings controls
        _backlightTimeoutCheckBox = nameScope.Find<ToggleSwitch>("BacklightTimeoutCheckBox");
        _lcdOverrideCheckBox = nameScope.Find<ToggleSwitch>("LcdOverrideCheckBox");
        _bootAnimAndSoundCheckBox = nameScope.Find<ToggleSwitch>("BootAnimAndSoundCheckBox");

        // Info Texts
        _thermalProfileInfoText = nameScope.Find<TextBlock>("ThermalProfileInfoText");
        _modelNameText = nameScope.Find<TextBlock>("ModelNameText");
        _laptopTypeText = nameScope.Find<TextBlock>("LaptopTypeText");
        _supportedFeaturesTextBlock = nameScope.Find<TextBlock>("SupportedFeaturesTextBlock");
        _daemonVersionText = nameScope.Find<TextBlock>("DaemonVersionText");
        _driverVersionText = nameScope.Find<TextBlock>("DriverVersionText");
        _guiVersionTextBlock = nameScope.Find<TextBlock>("ProjectVersionText");
        _daemonErrorGrid = nameScope.Find<Grid>("DaemonErrorGrid");

        // Set initial GUI version
        if (_guiVersionTextBlock != null)
            _guiVersionTextBlock.Text = $"v{UpdateChecker.Current}";

        _updateBanner = nameScope.Find<Border>("UpdateBanner");
        _updateText = nameScope.Find<TextBlock>("UpdateText");
        _updateStatusText = nameScope.Find<TextBlock>("UpdateStatusText");
        _powerSourceText = nameScope.Find<TextBlock>("PowerSourceText");
        _powerSourceIcon = nameScope.Find<MaterialIcon>("PowerSourceIcon");

        _curveFanSpeedRadioButton = nameScope.Find<RadioButton>("CurveFanSpeedRadioButton");
        _curveEditor = nameScope.Find<FanCurveEditor>("CurveEditor");
        _curveTitle = nameScope.Find<TextBlock>("CurveTitle");
        _curveHint = nameScope.Find<TextBlock>("CurveHint");
        _gpuCurveButton = nameScope.Find<RadioButton>("GpuCurveButton");
        _sameCurveSwitch = nameScope.Find<ToggleSwitch>("SameCurveSwitch");
        _autostartSwitch = nameScope.Find<ToggleSwitch>("AutostartSwitch");
        _autostartSwitch.IsChecked = Autostart.IsEnabled;
        _dashboard = nameScope.Find<Dashboard>("DashboardView");
    }

    private void AttachEventHandlers()
    {
        // Thermal Profile handlers (Use Click instead of IsCheckedChanged to prevent programmatic trigger loops)
        if (_lowPowerProfileButton != null) _lowPowerProfileButton.Click += ProfileButton_Click;
        if (_quietProfileButton != null) _quietProfileButton.Click += ProfileButton_Click;
        if (_balancedProfileButton != null) _balancedProfileButton.Click += ProfileButton_Click;
        if (_performanceProfileButton != null) _performanceProfileButton.Click += ProfileButton_Click;
        if (_turboProfileButton != null) _turboProfileButton.Click += ProfileButton_Click;

        // Power toggle switch
        if (_powerToggleSwitch != null)
        {
            _powerDetection = new PowerSourceDetection(_powerToggleSwitch);
            _powerToggleSwitch.PropertyChanged += (s, args) =>
            {
                if (args.Property.Name == "IsChecked") UpdateUIBasedOnPowerSource();
            };
            UpdateUIBasedOnPowerSource();
        }

        // Fan control handlers
        if (_manualFanSpeedRadioButton != null) _manualFanSpeedRadioButton.Click += ManualFanControlRadioBox_Click;
        if (_cpuFanSlider != null) _cpuFanSlider.PropertyChanged += CpuFanSlider_ValueChanged;
        if (_gpuFanSlider != null) _gpuFanSlider.PropertyChanged += GpuFanSlider_ValueChanged;
        if (_autoFanSpeedRadioButton != null) _autoFanSpeedRadioButton.Click += AutoFanSpeedRadioButtonClick;
        if (_setManualSpeedButton != null) _setManualSpeedButton.Click += SetManualSpeedButton_OnClick;

        _curveEditor.Edited += async (_, _) => await SaveCurveAsync(_curveEditor.Points);
        _dashboard.HistoryRangeChanged += async (_, _) => await RefreshHistoryAsync();
        _dashboard.PropertyChanged += (_, _) => ShowCurrentTemperature();

        // Battery calibration handlers
        if (_startCalibrationButton != null) _startCalibrationButton.Click += StartCalibrationButton_Click;
        if (_stopCalibrationButton != null) _stopCalibrationButton.Click += StopCalibrationButton_Click;
        if (_batteryLimitCheckBox != null) _batteryLimitCheckBox.Click += BatteryLimitCheckBox_Click;


        // Keyboard lighting handlers
        if (_keyBrightnessSlider != null) _keyBrightnessSlider.PropertyChanged += KeyboardBrightnessSlider_ValueChanged;
        if (_applyKeyboardColorsButton != null) _applyKeyboardColorsButton.Click += ApplyKeyboardColorsButton_Click;

        // Lighting effects handlers
        if (_lightingSpeedSlider != null) _lightingSpeedSlider.PropertyChanged += LightingSpeedSlider_ValueChanged;
        if (_lightingEffectsApplyButton != null) _lightingEffectsApplyButton.Click += LightingEffectsApplyButton_Click;

        // System settings handlers
        if (_backlightTimeoutCheckBox != null) _backlightTimeoutCheckBox.Click += BacklightTimeoutCheckBox_Click;
        if (_lcdOverrideCheckBox != null) _lcdOverrideCheckBox.Click += LcdOverrideCheckBox_Click;
        if (_bootAnimAndSoundCheckBox != null) _bootAnimAndSoundCheckBox.Click += BootSoundCheckBox_Click;
    }

    private void UpdateUIElementVisibility()
    {
        if (_settings == null) return;

        var nameScope = this.FindNameScope();
        var thermalProfilePanel = nameScope.Find<Border>("ThermalProfilePanel");
        var fanControlPanel = nameScope.Find<Border>("FanControlPanel");
        var batteryTab = nameScope.Find<TabItem>("BatteryPanel");
        var usbChargingPanel = nameScope.Find<Border>("UsbChargingPanel");
        var keyboardLightingTab = nameScope.Find<TabItem>("KeyboardLightingPanel");
        var zoneColorControlPanel = nameScope.Find<Border>("ZoneColorControlPanel");
        var keyboardEffectsPanel = nameScope.Find<Border>("KeyboardEffectsPanel");
        var systemSettingsTab = nameScope.Find<TabItem>("SystemSettingsPanel");

        if (thermalProfilePanel != null)
            thermalProfilePanel.IsVisible = _client.IsFeatureAvailable("thermal_profile") || AppState.DevMode;

        if (fanControlPanel != null)
            fanControlPanel.IsVisible = _client.IsFeatureAvailable("fan_speed") || AppState.DevMode;

        if (batteryTab != null)
        {
            var hasBatteryFeatures = _client.IsFeatureAvailable("battery_calibration") ||
                                     _client.IsFeatureAvailable("battery_limiter");
            batteryTab.IsVisible = hasBatteryFeatures;

            var calibrationControls = nameScope.Find<Border>("CalibrationControls");
            var limiterControls = nameScope.Find<Border>("LimiterControls");

            if (calibrationControls != null)
                calibrationControls.IsVisible = _client.IsFeatureAvailable("battery_calibration") || AppState.DevMode;

            if (limiterControls != null)
                limiterControls.IsVisible = _client.IsFeatureAvailable("battery_limiter") || AppState.DevMode;
        }

        var hasKeyboardFeatures = _client.IsFeatureAvailable("backlight_timeout") ||
                                  _client.IsFeatureAvailable("per_zone_mode") ||
                                  _client.IsFeatureAvailable("four_zone_mode");

        if (keyboardLightingTab != null)
            keyboardLightingTab.IsVisible = hasKeyboardFeatures;

        if (zoneColorControlPanel != null)
            zoneColorControlPanel.IsVisible = _client.IsFeatureAvailable("per_zone_mode") || AppState.DevMode;

        if (keyboardEffectsPanel != null)
            keyboardEffectsPanel.IsVisible = _client.IsFeatureAvailable("four_zone_mode") || AppState.DevMode;

        if (usbChargingPanel != null)
            usbChargingPanel.IsVisible = _client.IsFeatureAvailable("usb_charging") || AppState.DevMode;

        if (systemSettingsTab != null)
        {
            var hasSystemSettings = _client.IsFeatureAvailable("lcd_override") ||
                                    _client.IsFeatureAvailable("boot_animation_sound");

            var backlightControls = nameScope.Find<Border>("BacklightTimeoutControls");
            var lcdControls = nameScope.Find<Border>("LcdOverrideControls");
            var bootSoundControls = nameScope.Find<Border>("BootSoundControls");

            if (backlightControls != null)
                backlightControls.IsVisible = _client.IsFeatureAvailable("backlight_timeout") || AppState.DevMode;

            if (lcdControls != null)
                lcdControls.IsVisible = _client.IsFeatureAvailable("lcd_override") || AppState.DevMode;

            if (bootSoundControls != null)
                bootSoundControls.IsVisible = _client.IsFeatureAvailable("boot_animation_sound") || AppState.DevMode;
        }
    }

    private void UpdateUIBasedOnPowerSource()
    {
        var pluggedIn = _powerToggleSwitch?.IsChecked ?? false;
        SetText(_powerSourceText, pluggedIn ? "Plugged in" : "On battery");
        if (_powerSourceIcon != null)
            _powerSourceIcon.Kind = pluggedIn ? MaterialIconKind.PowerPlugOutline : MaterialIconKind.BatteryOutline;
        UpdateProfileButtons();
    }

    public async void InitializeAsync()
    {
        try
        {
            if (await _client.ConnectAsync())
            {
                await LoadSettingsAsync();
                _isInitialized = true;
                SetConnected(true);
                return;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error initializing: {ex.Message}");
        }

        SetConnected(false);
    }

    private void SetConnected(bool connected)
    {
        _isConnected = connected;
        if (_daemonErrorGrid != null) _daemonErrorGrid.IsVisible = !connected;
    }

    private async Task LoadSettingsAsync()
    {
        _settings = await _client.GetAllSettingsAsync() ?? new DAMXSettings();
        ApplySettingsToUI();
    }

    private void UpdateProfileButtons()
    {
        if (_settings?.ThermalProfile == null) return;

        var isPluggedIn = _powerToggleSwitch?.IsChecked ?? false;
        var profileConfigs =
            new Dictionary<string, (RadioButton button, string description, bool showOnBattery, bool showOnAC)>
            {
                {
                    "low-power",
                    (_lowPowerProfileButton,
                        "Lowest power use, for the longest battery life.", true, false)
                },
                { "quiet", (_quietProfileButton, "Low power limit, for silent work.", false, true) },
                {
                    "balanced",
                    (_balancedProfileButton, "Everyday use.", true, true)
                },
                {
                    "balanced-performance",
                    (_performanceProfileButton, "High power limit, for games.", false,
                        true)
                },
                {
                    "performance",
                    (_turboProfileButton, "Highest power limit, for long heavy loads.", false, true)
                }
            };

        // 1. Update visibility and enabled states
        foreach (var config in profileConfigs.Values)
            if (config.button != null)
            {
                config.button.IsVisible = false;
                config.button.IsEnabled = false;
            }

        foreach (var profile in _settings.ThermalProfile.Available)
        {
            var profileKey = profile.ToLower();
            if (profileConfigs.TryGetValue(profileKey, out var config) && config.button != null)
            {
                var shouldShow = isPluggedIn ? config.showOnAC : config.showOnBattery;
                config.button.IsEnabled = true;
                config.button.IsVisible = shouldShow || AppState.DevMode;
            }
        }

        // 2. Find target and explicitly set IsChecked on every button
        RadioButton? targetButton = null;
        if (!string.IsNullOrEmpty(_settings.ThermalProfile.Current))
        {
            var currentProfileKey = _settings.ThermalProfile.Current.ToLower();
            if (profileConfigs.TryGetValue(currentProfileKey, out var config) && config.button?.IsEnabled == true)
            {
                targetButton = config.button;
                if (_thermalProfileInfoText != null)
                    _thermalProfileInfoText.Text = config.description;
            }
        }

        foreach (var config in profileConfigs.Values)
            if (config.button != null)
                config.button.IsChecked = (config.button == targetButton);

        // Quiet mode keeps the fans on the automatic curve
        var fansAdjustable = targetButton != _quietProfileButton || AppState.DevMode;
        SetEnabled(_curveFanSpeedRadioButton, _settings.FanControl.CurveAllowed);
        SetEnabled(_manualFanSpeedRadioButton, fansAdjustable);
        SetEnabled(_maxFanSpeedRadioButton, fansAdjustable);
    }

    private void ApplySettingsToUI()
    {
        UpdateProfileButtons();

        SetCheckBox(_backlightTimeoutCheckBox, IsEnabledSetting(_settings.BacklightTimeout));
        SetCheckBox(_batteryLimitCheckBox, IsEnabledSetting(_settings.BatteryLimiter));

        var isCalibrating = IsEnabledSetting(_settings.BatteryCalibration);
        IsCalibrating = isCalibrating;
        SetEnabled(_startCalibrationButton, !isCalibrating);
        SetEnabled(_stopCalibrationButton, isCalibrating);
        SetText(_calibrationStatusTextBlock, isCalibrating ? "Running" : "Not running");

        SetCheckBox(_bootAnimAndSoundCheckBox, IsEnabledSetting(_settings.BootAnimationSound));
        SetCheckBox(_lcdOverrideCheckBox, IsEnabledSetting(_settings.LcdOverride));

        if (_usbChargingComboBox != null)
            _usbChargingComboBox.SelectedIndex = GetUsbChargingIndex(_settings.UsbCharging);

        ApplyFanSettings();

        ApplyKeyboardSettings();

        SetText(_keyBrightnessText, $"{_keyboardBrightness}%");
        SetText(_lightSpeedTextBlock, _lightingSpeed.ToString());
        SetText(_daemonVersionText, $"v{_settings.Version}");
        SetText(_driverVersionText, $"v{_settings.DriverVersion}");
        SetText(_laptopTypeText, _settings.LaptopType);
        SetText(_supportedFeaturesTextBlock, string.Join(", ", _settings.AvailableFeatures));
        SetText(_modelNameText, GetLinuxLaptopModel());

        UpdateUIElementVisibility();
    }

    private static bool IsEnabledSetting(string? value)
    {
        return (value ?? "0").Equals("1", StringComparison.OrdinalIgnoreCase);
    }

    private static int GetUsbChargingIndex(string? value)
    {
        return value switch
        {
            "10" => 1,
            "20" => 2,
            "30" => 3,
            _ => 0
        };
    }

    private void ApplyFanSettings()
    {
        int.TryParse(_settings.FanSpeed?.Cpu, out var cpu);
        int.TryParse(_settings.FanSpeed?.Gpu, out var gpu);

        var state = _settings.FanControl.State;
        _isManualFanControl = state == "fixed";

        // Keep the last fixed speeds on the sliders while something else is active
        if (_isManualFanControl)
        {
            if (_cpuFanSlider != null) _cpuFanSlider.Value = cpu;
            if (_gpuFanSlider != null) _gpuFanSlider.Value = gpu;
        }

        SetRadioButton(_autoFanSpeedRadioButton, state == "auto");
        SetRadioButton(_curveFanSpeedRadioButton, state == "curve");
        SetRadioButton(_maxFanSpeedRadioButton, state == "max");
        SetRadioButton(_manualFanSpeedRadioButton, _isManualFanControl);
        ApplyCurveSettings();
    }

    private void ApplyCurveSettings()
    {
        var fans = _settings.FanControl;
        if (fans.Cpu.Count < 2 || fans.Gpu.Count < 2 || _curveEditor.IsDragging) return;

        _cpuCurve = fans.Cpu;
        _gpuCurve = fans.Gpu;
        if (!SameCurve(_cpuCurve, _gpuCurve)) _sameCurveSwitch.IsChecked = false;
        _curveEditor.MinSpeed = fans.MinSpeed;
        _curveEditor.SafetyTemp = fans.SafetyTemp;

        var mode = _settings.ThermalProfile.Current switch
        {
            "low-power" => "Eco",
            "quiet" => "Quiet",
            "balanced" => "Balanced",
            "balanced-performance" => "Performance",
            "performance" => "Turbo",
            var other => other
        };
        SetText(_curveTitle, $"Curve for {mode} mode");
        SetText(_curveHint,
            "Drag a point: right is hotter, up is faster. The fans follow as soon as you let go, and each power mode " +
            $"keeps its own curve. From {fans.SafetyTemp}°C both fans always run at full speed.");
        ShowCurve();
    }

    private static bool SameCurve(List<int[]> a, List<int[]> b)
    {
        return a.SelectMany(p => p).SequenceEqual(b.SelectMany(p => p));
    }

    private bool IsEditingGpuCurve => _sameCurveSwitch.IsChecked != true && _gpuCurveButton.IsChecked == true;

    private void ShowCurve()
    {
        _curveEditor.LineBrush = this.FindResource(IsEditingGpuCurve ? "GpuBrush" : "CpuBrush") as IBrush ?? Brushes.White;
        _curveEditor.Points = IsEditingGpuCurve ? _gpuCurve : _cpuCurve;
        ShowCurrentTemperature();
    }

    private void ShowCurrentTemperature()
    {
        _curveEditor.CurrentTemp = IsEditingGpuCurve ? _dashboard.GpuTemp : _dashboard.CpuTemp;
    }

    private async Task SaveCurveAsync(List<int[]> points)
    {
        if (!_isConnected) return;
        var same = _sameCurveSwitch.IsChecked == true;
        if (same || !IsEditingGpuCurve) _cpuCurve = points;
        if (same || IsEditingGpuCurve) _gpuCurve = points;
        if (!await _client.SetFanCurveAsync(_settings.ThermalProfile.Current, _cpuCurve, _gpuCurve))
            await ShowMessageBox("Fan curve", "The daemon did not accept this curve. Its log has the details.");
        await LoadSettingsAsync();
    }

    private async void CurveFanSpeedRadioButton_OnClick(object? sender, RoutedEventArgs e)
    {
        await SaveCurveAsync(_curveEditor.Points);
    }

    private void CurveFan_OnClick(object? sender, RoutedEventArgs e)
    {
        ShowCurve();
    }

    private async void SameCurveSwitch_OnClick(object? sender, RoutedEventArgs e)
    {
        // The curve on the screen becomes the one for both
        if (_sameCurveSwitch.IsChecked == true) await SaveCurveAsync(_curveEditor.Points);
        else ShowCurve();
    }

    private async void CurvePreset_OnClick(object? sender, RoutedEventArgs e)
    {
        List<int[]> points = (sender as Button)?.Tag switch
        {
            "silent" => [[45, 20], [60, 25], [70, 35], [78, 50], [86, 70], [93, 100]],
            "cool" => [[35, 30], [45, 40], [55, 55], [65, 70], [75, 85], [82, 100]],
            _ => [[40, 20], [50, 25], [60, 35], [70, 50], [80, 70], [90, 100]]
        };
        _curveEditor.Points = points;
        await SaveCurveAsync(points);
    }

    private void AutostartSwitch_OnClick(object? sender, RoutedEventArgs e)
    {
        var enabled = _autostartSwitch.IsChecked == true;
        try
        {
            Autostart.Set(enabled);
            (Application.Current as App)?.ShowTrayIcon(enabled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _autostartSwitch.IsChecked = Autostart.IsEnabled;
            _ = ShowMessageBox("Start with the computer", ex.Message);
        }
    }

    private async Task RefreshHistoryAsync()
    {
        _ticksToHistory = 10;
        if (!_isConnected || !IsVisible) return;
        if (await _client.GetHistoryAsync(_dashboard.HistorySeconds) is { } history) _dashboard.ShowHistory(history);
    }

    private static string FormatFanSpeed(int speed)
    {
        return speed == 0 ? "Auto" : $"{speed}%";
    }

    private static void SetCheckBox(ToggleSwitch? checkBox, bool value)
    {
        if (checkBox != null)
            checkBox.IsChecked = value;
    }

    private static void SetRadioButton(RadioButton? radioButton, bool value)
    {
        if (radioButton != null)
            radioButton.IsChecked = value;
    }

    private static void SetEnabled(Control? control, bool value)
    {
        if (control != null)
            control.IsEnabled = value;
    }

    private static void SetText(TextBlock? textBlock, string? value)
    {
        if (textBlock != null)
            textBlock.Text = value ?? string.Empty;
    }

    private string GetLinuxLaptopModel()
    {
        try
        {
            if (File.Exists("/sys/class/dmi/id/product_name"))
                return File.ReadAllText("/sys/class/dmi/id/product_name").Trim();

            var startInfo = new ProcessStartInfo
            {
                FileName = "dmidecode",
                Arguments = "-s system-product-name",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            process?.WaitForExit();
            return process?.StandardOutput.ReadToEnd().Trim() ?? "Unknown";
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error getting laptop model: {ex.Message}");
            return "Unknown";
        }
    }

    private void ApplyKeyboardSettings()
    {
        if (!_settings.HasFourZoneKb)
            return;

        ApplySavedZonePresetToUI();

        if (!HasSavedZonePreset())
            ApplyPerZoneSettingsToUI();

        ApplyFourZoneSettingsToUI();
        ApplySavedLightingEffectPresetToUI();
    }

    private void ApplyPerZoneSettingsToUI()
    {
        if (!TryParsePerZoneMode(
                _settings.PerZoneMode,
                out var zone1,
                out var zone2,
                out var zone3,
                out var zone4,
                out var brightness))
            return;

        SetColorPicker(_zone1ColorPicker, zone1);
        SetColorPicker(_zone2ColorPicker, zone2);
        SetColorPicker(_zone3ColorPicker, zone3);
        SetColorPicker(_zone4ColorPicker, zone4);

        SetKeyboardBrightness(brightness);
    }

    private void ApplyFourZoneSettingsToUI()
    {
        if (!TryParseFourZoneMode(
                _settings.FourZoneMode,
                out var mode,
                out var speed,
                out var brightness,
                out var direction,
                out var red,
                out var green,
                out var blue))
            return;

        if (_lightingModeComboBox != null)
            _lightingModeComboBox.SelectedIndex = mode;

        SetLightingSpeed(speed);
        SetKeyboardBrightness(brightness);

        SetDirectionRadioButtons(direction);

        // Mode 2 / Neon often reports 0,0,0. Do not overwrite the color picker with black for that.
        if (mode != 2 || red != 0 || green != 0 || blue != 0)
            SetColorPicker(_lightEffectColorPicker, $"{red:X2}{green:X2}{blue:X2}");
    }

    private async Task ShowMessageBox(string title, string message)
    {
        var box = MessageBoxManager.GetMessageBoxStandard(title, message);
        await box.ShowWindowDialogAsync(this);
    }

    public void EnableDevMode(bool toEnable)
    {
        AppState.DevMode = toEnable;
        if (_powerToggleSwitch != null)
            _powerToggleSwitch.IsVisible = toEnable;
        ApplySettingsToUI();
    }

    private async void UpdatesButton_OnClick(object? sender, RoutedEventArgs e)
    {
        await CheckForUpdatesAsync(true);
    }

    private async Task CheckForUpdatesAsync(bool askedByUser)
    {
        if (askedByUser) SetText(_updateStatusText, "Checking…");
        try
        {
            var newer = await UpdateChecker.FindNewerAsync();
            if (newer != null)
            {
                SetText(_updateText, $"Version {newer} is available. You have {UpdateChecker.Current}.");
                if (_updateBanner != null) _updateBanner.IsVisible = true;
                SetText(_updateStatusText, $"Version {newer} is available.");
            }
            else if (askedByUser)
            {
                SetText(_updateStatusText, "You have the latest version.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Update check failed: {ex.Message}");
            if (askedByUser) SetText(_updateStatusText, "Could not reach GitHub. Check your connection and try again.");
        }
    }

    private void OpenRelease_OnClick(object? sender, RoutedEventArgs e)
    {
        OpenUrl(UpdateChecker.ReleasesUrl);
    }

    private void DismissUpdate_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_updateBanner != null) _updateBanner.IsVisible = false;
    }

    private void ProjectPage_OnClick(object? sender, RoutedEventArgs e)
    {
        OpenUrl(UpdateChecker.ProjectUrl);
    }

    private void IssuePageButton_OnClick(object? sender, RoutedEventArgs e)
    {
        OpenUrl(UpdateChecker.ProjectUrl + "/issues");
    }

    private static void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo("xdg-open", url) { UseShellExecute = false });
    }

    private void InternalsMangerWindow_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_settings == null) return;
        var internalsManagerWindow = new InternalsManager(this);
        internalsManagerWindow.ShowDialog(this);
    }


    private async void SyncTimer_Tick(object? sender, EventArgs e)
    {
        if (_isPolling) return;
        _isPolling = true;
        try
        {
            if (!_isConnected || !_isInitialized)
            {
                if (!await _client.ConnectAsync()) return;
                await LoadSettingsAsync();
                _isInitialized = true;
                SetConnected(true);
                return;
            }

            if (--_ticksToHistory <= 0) await RefreshHistoryAsync();

            // Pick up changes made with the mode key or the widget
            var old = _settings;
            var current = await _client.GetAllSettingsAsync();
            if (current?.ThermalProfile == null || !ReferenceEquals(old, _settings)) return;

            var profileChanged = current.ThermalProfile.Current != old.ThermalProfile?.Current;
            // A running curve changes the speed all the time; that is not a new setting
            var fansChanged = current.FanControl.State != old.FanControl.State ||
                              (current.FanControl.State != "curve" &&
                               (current.FanSpeed?.Cpu != old.FanSpeed?.Cpu ||
                                current.FanSpeed?.Gpu != old.FanSpeed?.Gpu)) ||
                              !SameCurve(current.FanControl.Cpu, old.FanControl.Cpu) ||
                              !SameCurve(current.FanControl.Gpu, old.FanControl.Gpu);
            _settings = current;
            if (profileChanged) UpdateProfileButtons();
            if (profileChanged || fansChanged) ApplyFanSettings();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Lost the daemon: {ex.Message}");
            SetConnected(false);
        }
        finally
        {
            _isPolling = false;
        }
    }

    private async void ProfileButton_Click(object? sender, RoutedEventArgs e)
    {
        if (!_isInitialized || !_isConnected || sender is not RadioButton button || button.IsChecked != true) return;

        var profile = button.Name switch
        {
            "LowPowerProfileButton" => "low-power",
            "QuietProfileButton" => "quiet",
            "PerformanceProfileButton" => "balanced-performance",
            "TurboProfileButton" => "performance",
            _ => "balanced"
        };

        // The daemon also sets the fans to what is saved for this mode
        await _client.SetThermalProfileAsync(profile);
        await LoadSettingsAsync();
    }

    private void ManualFanControlRadioBox_Click(object sender, RoutedEventArgs e)
    {
        _isManualFanControl = true;
        if (_manualFanSpeedRadioButton != null) _manualFanSpeedRadioButton.IsChecked = true;
        if (_autoFanSpeedRadioButton != null) _autoFanSpeedRadioButton.IsChecked = false;
    }

    private void CpuFanSlider_ValueChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Slider.ValueProperty)
        {
            _cpuFanSpeed = Convert.ToInt32(e.NewValue);
            if (_cpuFanTextBlock != null)
                _cpuFanTextBlock.Text = FormatFanSpeed(_cpuFanSpeed);
        }
    }

    private void GpuFanSlider_ValueChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Slider.ValueProperty)
        {
            _gpuFanSpeed = Convert.ToInt32(e.NewValue);
            if (_gpuFanTextBlock != null)
                _gpuFanTextBlock.Text = FormatFanSpeed(_gpuFanSpeed);
        }
    }

    private async void SetManualSpeedButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (!_isConnected || _isSettingFanSpeed)
            return;

        _isSettingFanSpeed = true;

        if (_setManualSpeedButton != null)
            _setManualSpeedButton.IsEnabled = false;

        try
        {
            await _client.SetFanSpeedAsync(_cpuFanSpeed, _gpuFanSpeed);
        }
        catch (Exception ex)
        {
            await ShowMessageBox(
                "Fan Speed Error",
                $"Failed to set fan speed: {ex.Message}"
            );
        }
        finally
        {
            _isSettingFanSpeed = false;

            if (_setManualSpeedButton != null)
                _setManualSpeedButton.IsEnabled = true;
        }
    }

    private async void AutoFanSpeedRadioButtonClick(object sender, RoutedEventArgs e)
    {
        if (_isConnected)
        {
            await _client.SetFanSpeedAsync(0, 0);
            _isManualFanControl = false;
            if (_manualFanSpeedRadioButton != null) _manualFanSpeedRadioButton.IsChecked = false;
            await LoadSettingsAsync();
        }
    }

    private async void MaxFanSpeedRadioButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (!_isConnected)
            return;

        _cpuFanSpeed = 100;
        _gpuFanSpeed = 100;
        _isManualFanControl = false;

        if (_cpuFanSlider != null)
            _cpuFanSlider.Value = 100;

        if (_gpuFanSlider != null)
            _gpuFanSlider.Value = 100;

        if (_cpuFanTextBlock != null)
            _cpuFanTextBlock.Text = "100%";

        if (_gpuFanTextBlock != null)
            _gpuFanTextBlock.Text = "100%";

        await _client.SetFanSpeedAsync(100, 100);
    }

    private async void StartCalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected)
        {
            await _client.SetBatteryCalibrationAsync(true);
            if (_startCalibrationButton != null) _startCalibrationButton.IsEnabled = false;
            if (_stopCalibrationButton != null) _stopCalibrationButton.IsEnabled = true;
            if (_calibrationStatusTextBlock != null) _calibrationStatusTextBlock.Text = "Running";
        }
    }

    private async void StopCalibrationButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected)
        {
            await _client.SetBatteryCalibrationAsync(false);
            if (_startCalibrationButton != null) _startCalibrationButton.IsEnabled = true;
            if (_stopCalibrationButton != null) _stopCalibrationButton.IsEnabled = false;
            if (_calibrationStatusTextBlock != null) _calibrationStatusTextBlock.Text = "Not running";
        }
    }

    private async void BatteryLimitCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected && sender is ToggleSwitch checkBox)
            await _client.SetBatteryLimiterAsync(checkBox.IsChecked ?? false);
    }

    private void KeyboardBrightnessSlider_ValueChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Slider.ValueProperty)
            SetKeyboardBrightness(Convert.ToInt32(e.NewValue), false);
    }

    private async void ApplyKeyboardColorsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected && _settings.HasFourZoneKb)
        {
            await _client.SetPerZoneModeAsync(
                ToRgbHex(_zone1ColorPicker?.Color ?? Color.Parse(DefaultZone1Color)),
                ToRgbHex(_zone2ColorPicker?.Color ?? Color.Parse(DefaultZone2Color)),
                ToRgbHex(_zone3ColorPicker?.Color ?? Color.Parse(DefaultZone3Color)),
                ToRgbHex(_zone4ColorPicker?.Color ?? Color.Parse(DefaultZone4Color)),
                _keyboardBrightness
            );

            SaveZonePresetFromUI();
        }
    }

    private void LightingSpeedSlider_ValueChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Slider.ValueProperty)
            SetLightingSpeed(Convert.ToInt32(e.NewValue), false);
    }

    private async void LightingEffectsApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if ((_isConnected && _settings.HasFourZoneKb) || AppState.DevMode)
        {
            var mode = _lightingModeComboBox?.SelectedIndex ?? 0;

            var direction = GetSelectedDirection();

            var color = _lightEffectColorPicker?.Color ?? Color.Parse(DefaultEffectColor);

            if (mode == 0)
            {
                var rgb = ToRgbHex(color);

                await _client.SetPerZoneModeAsync(
                    rgb,
                    rgb,
                    rgb,
                    rgb,
                    _keyboardBrightness
                );

                SaveLightingEffectPresetFromUI(mode, direction, color);

                return;
            }

            await _client.SetFourZoneModeAsync(
                mode,
                _lightingSpeed,
                _keyboardBrightness,
                direction,
                color.R,
                color.G,
                color.B
            );

            SaveLightingEffectPresetFromUI(mode, direction, color);
        }
    }

    private async void BacklightTimeoutCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected && sender is ToggleSwitch checkBox)
            await _client.SetBacklightTimeoutAsync(checkBox.IsChecked ?? false);
    }

    private async void LcdOverrideCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected && sender is ToggleSwitch checkBox)
            await _client.SetLcdOverrideAsync(checkBox.IsChecked ?? false);
    }

    private async void BootSoundCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected && sender is ToggleSwitch checkBox)
            await _client.SetBootAnimationSoundAsync(checkBox.IsChecked ?? false);
    }

    private async void UsbChargingComboBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isConnected && _settings != null && _usbChargingComboBox != null)
        {
            var level = _usbChargingComboBox.SelectedIndex switch
            {
                1 => 10,
                2 => 20,
                3 => 30,
                _ => 0
            };
            // Also raised while loading the settings; only send what the user changed
            if (_usbChargingComboBox.SelectedIndex == GetUsbChargingIndex(_settings.UsbCharging)) return;
            _settings.UsbCharging = level.ToString();
            await _client.SetUsbChargingAsync(level);
        }
    }

    private void SetKeyboardBrightness(int brightness, bool updateSlider = true)
    {
        _keyboardBrightness = brightness;

        if (updateSlider && _keyBrightnessSlider != null)
            _keyBrightnessSlider.Value = brightness;

        SetText(_keyBrightnessText, $"{brightness}%");
    }

    private void SetLightingSpeed(int speed, bool updateSlider = true)
    {
        _lightingSpeed = speed;

        if (updateSlider && _lightingSpeedSlider != null)
            _lightingSpeedSlider.Value = speed;

        SetText(_lightSpeedTextBlock, speed.ToString());
    }

    private static string ToRgbHex(Color color)
    {
        return $"{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static void SetColorPicker(ColorPicker? picker, string rgbHex)
    {
        if (picker == null)
            return;

        var normalized = NormalizeRgbHex(rgbHex);
        if (normalized == null)
            return;

        picker.Color = Color.Parse($"#{normalized}");
    }

    private static string? NormalizeRgbHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var hex = value.Trim();

        if (hex.StartsWith('#'))
            hex = hex[1..];

        if (hex.Length != 6)
            return null;

        foreach (var c in hex)
            if (!Uri.IsHexDigit(c))
                return null;

        return hex.ToUpperInvariant();
    }

    private static bool TryParsePerZoneMode(
        string? value,
        out string zone1,
        out string zone2,
        out string zone3,
        out string zone4,
        out int brightness)
    {
        zone1 = "";
        zone2 = "";
        zone3 = "";
        zone4 = "";
        brightness = 100;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var parts = value.Trim().Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length != 5)
            return false;

        zone1 = NormalizeRgbHex(parts[0]) ?? "";
        zone2 = NormalizeRgbHex(parts[1]) ?? "";
        zone3 = NormalizeRgbHex(parts[2]) ?? "";
        zone4 = NormalizeRgbHex(parts[3]) ?? "";

        if (zone1.Length != 6 ||
            zone2.Length != 6 ||
            zone3.Length != 6 ||
            zone4.Length != 6)
            return false;

        if (!int.TryParse(parts[4], out brightness))
            return false;

        return brightness is >= 0 and <= 100;
    }

    private static bool TryParseFourZoneMode(
        string? value,
        out int mode,
        out int speed,
        out int brightness,
        out int direction,
        out int red,
        out int green,
        out int blue)
    {
        mode = 0;
        speed = 5;
        brightness = 100;
        direction = DirectionRightToLeft;
        red = 0;
        green = 0;
        blue = 0;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var parts = value.Trim().Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length != 7)
            return false;

        return int.TryParse(parts[0], out mode) &&
               mode is >= 0 and <= 7 &&
               int.TryParse(parts[1], out speed) &&
               speed is >= 0 and <= 9 &&
               int.TryParse(parts[2], out brightness) &&
               brightness is >= 0 and <= 100 &&
               int.TryParse(parts[3], out direction) &&
               direction is >= DirectionLeftToRight and <= DirectionRightToLeft &&
               int.TryParse(parts[4], out red) &&
               red is >= 0 and <= 255 &&
               int.TryParse(parts[5], out green) &&
               green is >= 0 and <= 255 &&
               int.TryParse(parts[6], out blue) &&
               blue is >= 0 and <= 255;
    }

    private static bool HasSavedZonePreset()
    {
        return File.Exists(KeyboardZonePresetPath);
    }

    private void ApplySavedZonePresetToUI()
    {
        if (!File.Exists(KeyboardZonePresetPath))
            return;

        try
        {
            var value = File.ReadAllText(KeyboardZonePresetPath).Trim();

            if (!TryParsePerZoneMode(
                    value,
                    out var zone1,
                    out var zone2,
                    out var zone3,
                    out var zone4,
                    out var brightness))
                return;

            SetColorPicker(_zone1ColorPicker, zone1);
            SetColorPicker(_zone2ColorPicker, zone2);
            SetColorPicker(_zone3ColorPicker, zone3);
            SetColorPicker(_zone4ColorPicker, zone4);

            _keyboardBrightness = brightness;

            if (_keyBrightnessSlider != null)
                _keyBrightnessSlider.Value = brightness;

            if (_keyBrightnessText != null)
                _keyBrightnessText.Text = $"{brightness}%";
        }
        catch
        {
            // Ignore broken preset file and let daemon settings win.
        }
    }

    private void SaveZonePresetFromUI()
    {
        try
        {
            WritePresetFile(KeyboardZonePresetPath, CreateZonePresetValueFromUI());
        }
        catch
        {
            // Failing to save a UI preset should not break keyboard control.
        }
    }

    private string CreateZonePresetValueFromUI()
    {
        var zone1 = ToRgbHex(_zone1ColorPicker?.Color ?? Color.Parse(DefaultZone1Color));
        var zone2 = ToRgbHex(_zone2ColorPicker?.Color ?? Color.Parse(DefaultZone2Color));
        var zone3 = ToRgbHex(_zone3ColorPicker?.Color ?? Color.Parse(DefaultZone3Color));
        var zone4 = ToRgbHex(_zone4ColorPicker?.Color ?? Color.Parse(DefaultZone4Color));

        return $"{zone1},{zone2},{zone3},{zone4},{_keyboardBrightness}";
    }

    private void ApplySavedLightingEffectPresetToUI()
    {
        if (!File.Exists(KeyboardLightingEffectPresetPath))
            return;

        try
        {
            var value = File.ReadAllText(KeyboardLightingEffectPresetPath).Trim();

            if (!TryParseFourZoneMode(
                    value,
                    out var mode,
                    out var speed,
                    out var brightness,
                    out var direction,
                    out var red,
                    out var green,
                    out var blue))
                return;

            if (_lightingModeComboBox != null)
                _lightingModeComboBox.SelectedIndex = mode;

            SetLightingSpeed(speed);
            SetKeyboardBrightness(brightness);
            SetDirectionRadioButtons(direction);

            SetColorPicker(_lightEffectColorPicker, $"{red:X2}{green:X2}{blue:X2}");
        }
        catch
        {
            // Ignore broken preset file and let daemon settings win.
        }
    }

    private void SaveLightingEffectPresetFromUI(int mode, int direction, Color color)
    {
        try
        {
            WritePresetFile(
                KeyboardLightingEffectPresetPath,
                $"{mode},{_lightingSpeed},{_keyboardBrightness},{direction},{color.R},{color.G},{color.B}"
            );
        }
        catch
        {
            // Failing to save a UI preset should not break keyboard control.
        }
    }

    private static void WritePresetFile(string path, string value)
    {
        Directory.CreateDirectory(AppDataFolderPath);
        File.WriteAllText(path, value);
    }

    private int GetSelectedDirection()
    {
        if (_leftToRightRadioButton?.IsChecked == true)
            return DirectionLeftToRight;

        if (_rightToLeftRadioButton?.IsChecked == true)
            return DirectionRightToLeft;

        return DirectionLeftToRight;
    }

    private void SetDirectionRadioButtons(int direction)
    {
        if (_leftToRightRadioButton != null)
            _leftToRightRadioButton.IsChecked = direction == DirectionLeftToRight;

        if (_rightToLeftRadioButton != null)
            _rightToLeftRadioButton.IsChecked = direction == DirectionRightToLeft;
    }

    public static class AppState
    {
        public static bool DevMode { get; set; }
    }

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    #endregion
}