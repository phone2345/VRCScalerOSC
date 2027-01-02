using System.ComponentModel;
using System.Globalization;
using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using VRCScalerOSC.Controller;
using VRCScalerOSC.Localization;
using VRCScalerOSC.Model;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC_Avalonia.View
{
    /// <summary>The window of the Linux version. Layout and functions follow ScalerForm of the Windows version, see Docs/UI_SPEC.md.</summary>
    public partial class ScalerWindow : Window
    {
        private const int AbsoluteButtonCount = 25;
        private const int PercentButtonCount = 8;
        // Font size ratios of the Windows form for 1x..4x.
        private static readonly double[] SizeFactors = [1, 18 / 14.25, 21.75 / 14.25, 26.25 / 14.25];

        private readonly Controller_Scaler _controller;
        private readonly ViewModel_Scaler _viewModel;
        private readonly ScalerSetting _setting;
        private readonly List<Button> _valueButtons = [];
        private Localization _loc = new();
        private HeightRange _heightRange = HeightRange.UserSettings;
        private double _sizeFactor = 1;
        // True while controls are being updated from the view model, so that they do not write back.
        private bool _syncing;
        private bool _isLiteMode;
        private bool _isHoldScaling;
        private PlatformThemeVariant _systemTheme;

        private enum HeightRange { None, Avatar, World, Advanced, Limit, UserSettings }

        public ScalerWindow() : this(new Controller_Scaler(new ScalerSetting(), new ViewModel_Scaler())) { }

        public ScalerWindow(Controller_Scaler controller)
        {
            InitializeComponent();
            _controller = controller;
            _viewModel = controller.ViewModelScaler;
            _setting = controller.CustomSetting;
            _viewModel.RandomReceiverPort = _setting.ServerOSC_RandomReceiverPort;
            _viewModel.TargetEyeHeight = _setting.FormTargetEyeHeight;

            Title = $"VRC Scaler OSC v{Version}";
            CreateValueButtons();
            SetLanguage(AppEnvironment.DetectLanguage());
            AttachHandlers();
            AttachTheme();
            Opened += OnOpened;
            Closed += (_, _) => _controller.OSCStop();
        }

        private static string Version
            => $"{ViewModel_Scaler.AppVersion.Major}.{ViewModel_Scaler.AppVersion.Minor}.{ViewModel_Scaler.AppVersion.Build}";

        private void OnOpened(object? sender, EventArgs e)
        {
            // OSC callbacks arrive on worker threads; the view model posts its notifications to this context.
            if (SynchronizationContext.Current != null)
            {
                _viewModel.SetContext(SynchronizationContext.Current);
            }
            RunOsc(_controller.OSCSetup);
        }

        private void AttachHandlers()
        {
            _viewModel.PropertyChanged += (_, e) => SyncFromViewModel(e.PropertyName);

            // Height
            TextHeight.LostFocus += (_, _) => ApplyHeightText();
            TextHeight.KeyDown += (_, e) => { if (e.Key == Key.Enter) ApplyHeightText(); };
            ButtonHeightList.Click += (_, _) => ShowValueList(ButtonHeightList, TextHeight, _viewModel.TargetEyeHeightList, ApplyHeightText);
            ComboUnit.SelectionChanged += (_, _) => { if (!_syncing && ComboUnit.SelectedIndex >= 0) _controller.SetIsMultiplier(ComboUnit.SelectedIndex == 1); };
            ButtonResetHeight.Click += OnResetHeight;
            ButtonHeightRange.Click += (_, _) => ShowHeightRangeMenu();

            // Speed
            TextTime.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) ApplySpeedText(); };
            TextRate.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) ApplySpeedText(); };
            TextTime.LostFocus += (_, _) => SyncFromViewModel(nameof(_viewModel.ScalingTime));
            TextRate.LostFocus += (_, _) => SyncFromViewModel(nameof(_viewModel.ScalingRate));
            ButtonSpeedList.Click += (_, _) =>
            {
                if (_viewModel.FixedRate) ShowValueList(ButtonSpeedList, TextRate, _viewModel.ScalingRateDefaultList, ApplySpeedText);
                else ShowValueList(ButtonSpeedList, TextTime, _viewModel.ScalingTimeDefaultList, ApplySpeedText);
            };
            OnToggle(CheckFixedRate, _controller.SetFixedRate);
            OnToggle(CheckAutoAbort, _controller.SetAutoAbort);

            // Scaling
            ButtonScale.Click += OnStartScaling;
            ButtonStop.Click += OnStopScaling;

            // Gesture
            ComboGesture.SelectionChanged += (_, _) => { if (!_syncing) _controller.SetGestureScaling(ComboGesture.SelectedIndex); };
            OnToggle(CheckWorldScaling, _controller.SetWorldScaling);
            OnToggle(CheckDoubleMute, _controller.SetGestureMuteDoubleClickMode);

            // Window
            ButtonLanguage.Click += (_, _) => ShowMenu(ButtonLanguage,
            [
                MenuEntry("English", () => SetLanguage(Localization.LocalizationId.enUS)),
                MenuEntry("日本語", () => SetLanguage(Localization.LocalizationId.jaJP)),
                MenuEntry("한국어", () => SetLanguage(Localization.LocalizationId.koKR)),
                MenuEntry("简体中文", () => SetLanguage(Localization.LocalizationId.zhCN)),
                MenuEntry("繁體中文", () => SetLanguage(Localization.LocalizationId.zhTW)),
            ]);
            ButtonSize.Click += (_, _) => ShowMenu(ButtonSize,
                [.. SizeFactors.Select((factor, i) => MenuEntry($"{i + 1}x", () => SetWindowSize(factor)))]);
            ButtonLite.Click += (_, _) => SetLiteMode(!_isLiteMode);

            // OSC
            TextIP.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && !_syncing) _viewModel.IP = TextIP.Text ?? ""; };
            TextSendPort.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && !_syncing) _viewModel.SendPort = TextSendPort.Text ?? ""; };
            TextReceivePort.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && !_syncing) _viewModel.ReceivePort = TextReceivePort.Text ?? ""; };
            OnToggle(CheckRandomPort, value => _viewModel.RandomReceiverPort = value);
            ButtonOscSetup.Click += OnOscSetup;
            ButtonOscToggle.Click += (_, _) => RunOsc(_viewModel.IsOSCRunning ? _controller.OSCStop : _controller.OSCStart);

            // Custom settings
            ButtonImport.Click += OnImport;
            ButtonExport.Click += OnExport;

            // Lite mode
            OnToggle(CheckMultiplier, _controller.SetIsMultiplier);
            foreach (Button button in new[] { ButtonGrow, ButtonShrink })
            {
                // Buttons mark the press as handled, so take it before them.
                button.AddHandler(PointerPressedEvent, OnHoldPressed, RoutingStrategies.Tunnel);
                button.AddHandler(PointerReleasedEvent, (_, _) => EndHoldScaling(), RoutingStrategies.Tunnel);
                button.PointerCaptureLost += (_, _) => EndHoldScaling();
            }
            Deactivated += (_, _) => EndHoldScaling();
            ButtonStopLite.Click += OnStopScaling;
            ButtonResetLite.Click += OnResetHeight;
        }

        private void OnToggle(CheckBox checkBox, Action<bool> action)
            => checkBox.IsCheckedChanged += (_, _) => { if (!_syncing) action(checkBox.IsChecked == true); };

        #region View model -> controls

        /// <summary>Shows one property of the view model, or all of them without a name.</summary>
        private void SyncFromViewModel(string? property = null)
        {
            bool Is(params string[] names) => property == null || names.Contains(property);

            bool wasSyncing = _syncing;
            _syncing = true;
            try
            {
                if (Is(nameof(_viewModel.IP))) TextIP.Text = _viewModel.IP;
                if (Is(nameof(_viewModel.SendPort))) TextSendPort.Text = _viewModel.SendPort;
                if (Is(nameof(_viewModel.ReceivePort))) TextReceivePort.Text = _viewModel.ReceivePort;
                if (Is(nameof(_viewModel.RandomReceiverPort))) CheckRandomPort.IsChecked = _viewModel.RandomReceiverPort;
                if (Is(nameof(_viewModel.IsOSCRunning)))
                {
                    ButtonOscToggle.Content = _viewModel.IsOSCRunning ? _loc.OSCStop : _loc.OSCStart;
                    ButtonOscToggle.Classes.Set("danger", _viewModel.IsOSCRunning);
                }

                // Do not overwrite what the user is typing.
                if (Is(nameof(_viewModel.TargetEyeHeight)) && !TextHeight.IsFocused) TextHeight.Text = _viewModel.TargetEyeHeight.ToString("0.##");
                if (Is(nameof(_viewModel.ScalingTime)) && !TextTime.IsFocused) TextTime.Text = _viewModel.ScalingTime.ToString("0.##");
                if (Is(nameof(_viewModel.ScalingRate)) && !TextRate.IsFocused) TextRate.Text = _viewModel.ScalingRate.ToString("0.#####");

                if (Is(nameof(_viewModel.AutoAbort))) CheckAutoAbort.IsChecked = _viewModel.AutoAbort;
                if (Is(nameof(_viewModel.FixedRate)))
                {
                    CheckFixedRate.IsChecked = _viewModel.FixedRate;
                    TextRate.IsVisible = _viewModel.FixedRate;
                    TextTime.IsVisible = !_viewModel.FixedRate;
                    TitleSpeed.Text = _viewModel.FixedRate ? _loc.GroupBoxScalingRate : _loc.GroupBoxScalingTime;
                    LabelSpeedUnit.Text = _viewModel.FixedRate ? _loc.LabelRate : _loc.LabelSec;
                }
                if (Is(nameof(_viewModel.IsMultiplier)))
                {
                    ComboUnit.SelectedIndex = _viewModel.IsMultiplier ? 1 : 0;
                    CheckMultiplier.IsChecked = _viewModel.IsMultiplier;
                    UpdateValueButtons();
                }

                if (Is(nameof(_viewModel.GestureMode))) ComboGesture.SelectedIndex = _viewModel.GestureMode;
                if (Is(nameof(_viewModel.WorldScaling))) CheckWorldScaling.IsChecked = _viewModel.WorldScaling;
                if (Is(nameof(_viewModel.DoubleClickMuteCanSetGesture))) CheckDoubleMute.IsChecked = _viewModel.DoubleClickMuteCanSetGesture;

                if (Is(nameof(_viewModel.MinEyeHeight), nameof(_viewModel.MaxEyeHeight)))
                {
                    LabelHeightRange.Text = $"{_loc.LabelHeightRange}: {_viewModel.MinEyeHeight:0.##} ~ {_viewModel.MaxEyeHeight:0.##}{_loc.LabelMeters}";
                }

                if (Is(nameof(_viewModel.ScalingPercentage), nameof(_viewModel.ScalingCountdownSeconds),
                    nameof(_viewModel.CurrentTargetEyeHeight), nameof(_viewModel.IsInitialized)))
                {
                    ProgressScaling.Value = _viewModel.ScalingPercentage;
                    LabelProgress.Text = FormatProgress();
                }

                bool initChanged = Is(nameof(_viewModel.IsInitialized));
                if (initChanged || Is(nameof(_viewModel.CurrentEyeHeight))) ValueCurrent.Text = FormatHeight(_viewModel.CurrentEyeHeight);
                if (initChanged || Is(nameof(_viewModel.AvatarDefaultEyeHeight))) ValueDefault.Text = FormatHeight(_viewModel.AvatarDefaultEyeHeight);
                if (initChanged || Is(nameof(_viewModel.AvatarScaleFactor)))
                {
                    ValueFactor.Text = _viewModel.IsInitialized ? _viewModel.AvatarScaleFactor.ToString("0.#####") : _loc.WaitLoading;
                }
                if (Is(nameof(_viewModel.ShowGetWristInfoFailedLabel))) LabelWristFailed.IsVisible = _viewModel.ShowGetWristInfoFailedLabel;
                if (Is(nameof(_viewModel.ScalerUnUsable))) LabelScalingDisabled.IsVisible = _viewModel.ScalerUnUsable;
                if (Is(nameof(_viewModel.ShowCheckVRChatOSCLabel))) LabelCheckOSC.IsVisible = _viewModel.ShowCheckVRChatOSCLabel;
            }
            finally
            {
                _syncing = wasSyncing;
            }
        }

        private string FormatHeight(float value)
        {
            if (!_viewModel.IsInitialized) return _loc.WaitLoading;
            return value.ToString(value >= 100f ? "0m" : value >= 10f ? "0.0m" : "0.00m");
        }

        private string FormatProgress()
        {
            int seconds = _viewModel.ScalingCountdownSeconds;
            int percent = _viewModel.ScalingPercentage;
            if (!_viewModel.IsInitialized || seconds < 0) return "";
            string time = seconds switch
            {
                0 when percent is > 0 and < 100 => "<1",
                < 60 => $"{seconds}",
                < 3600 => $"{seconds / 60:00}:{seconds % 60:00}",
                _ => $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}",
            };
            return $"{time} ({percent}%) → {_viewModel.CurrentTargetEyeHeight:0.##}m";
        }

        private void SetLanguage(Localization.LocalizationId id)
        {
            _loc = AppEnvironment.CreateLocalization(id);

            TitleHeight.Text = _loc.GroupBoxHeight;
            ButtonResetHeight.Content = _loc.ButtonResetHeight;
            CheckFixedRate.Content = _loc.CheckBoxFixedRate;
            CheckAutoAbort.Content = _loc.CheckBoxAutoAbort;
            ButtonScale.Content = _loc.ButtonChangeScale;
            ButtonStop.Content = _loc.ButtonStop;
            TitleGesture.Text = _loc.GroupBoxGesture;
            CheckWorldScaling.Content = _loc.CheckBoxWorldScaling;
            CheckDoubleMute.Content = _loc.CheckBoxGestureMuteDoubleClickMode;
            Avalonia.Automation.AutomationProperties.SetName(ButtonLanguage, _loc.ButtonLanguage);
            ButtonSize.Content = _loc.ButtonFormSize;
            UpdateModeButton();
            TitleOsc.Text = _loc.GroupBoxOSCConfig;
            LabelIP.Text = _loc.LabelOSCIP;
            LabelSendPort.Text = _loc.LabelOSCSendPort;
            LabelReceivePort.Text = _loc.LabelOSCReceivePort;
            CheckRandomPort.Content = _loc.CheckBoxOSCRandomReceiverPort;
            ButtonOscSetup.Content = _loc.ButtonOSCSetup;
            TitleCustom.Text = _loc.GroupBoxCustom;
            ButtonImport.Content = _loc.ButtonCustomImport;
            ButtonExport.Content = _loc.ButtonCustomExport;
            ButtonGrow.Content = "▲ " + _loc.ButtonGrow;
            ButtonShrink.Content = "▼ " + _loc.ButtonShrink;
            CheckInstant.Content = _loc.CheckBoxInstant;
            CheckMultiplier.Content = _loc.CheckBoxIsMultiplier;
            ButtonStopLite.Content = _loc.ButtonStop;
            ButtonResetLite.Content = _loc.ButtonResetHeightLite;
            LabelCurrent.Text = _loc.LabelCEH;
            LabelDefault.Text = _loc.LabelDEH;
            LabelFactor.Text = _loc.LabelSF;
            LabelWristFailed.Text = _loc.LabelGetWristInfoFailed;
            LabelScalingDisabled.Text = _loc.LabelAvatarScalingDisabled;
            LabelCheckOSC.Text = _loc.LabelCheckVRChatOSC;

            _syncing = true;
            ComboUnit.ItemsSource = new[] { _loc.LabelMeters, _loc.LabelMultiplier };
            ComboGesture.ItemsSource = new[]
            {
                _loc.ComboBoxGesture0, _loc.ComboBoxGesture1, _loc.ComboBoxGesture2, _loc.ComboBoxGesture3, _loc.ComboBoxGesture4,
                _loc.ComboBoxGesture5, _loc.ComboBoxGesture6, _loc.ComboBoxGesture7, _loc.ComboBoxGesture8, _loc.ComboBoxGesture9,
            };
            _syncing = false;
            SyncFromViewModel();
        }

        #endregion

        #region Height and speed input

        /// <summary>Accepts a height, feet and inches (5'7"), a percentage of the current height (50%) or a change of it (+10%).</summary>
        private void ApplyHeightText()
        {
            string text = (TextHeight.Text ?? "").Trim();
            if (Controller_Scaler.TryConvertFtInToMeters(text, out float meters))
            {
                _controller.SetIsMultiplier(false);
                text = meters.ToString("0.##");
            }
            else if (text.EndsWith('%') && TryParse(text.TrimEnd('%'), out float percent))
            {
                float basis = _viewModel.IsMultiplier ? _viewModel.AvatarScaleFactor : _viewModel.CurrentEyeHeight;
                float offset = text[0] is '+' or '-' ? 1f : 0f;
                text = (basis * (offset + percent / 100f)).ToString("0.##");
            }

            if (TryParse(text, out float eyeHeight))
            {
                if (TextHeight.Text != text)
                {
                    TextHeight.Text = text;
                    TextHeight.CaretIndex = text.Length;
                }
                _controller.SetTargetEyeHeight(eyeHeight);
            }
        }

        private void ApplySpeedText()
        {
            if (_syncing) return;
            if (TryParse(TextHeight.Text, out float eyeHeight))
            {
                _viewModel.TargetEyeHeight = eyeHeight;
            }
            if (_viewModel.FixedRate && TryParse(TextRate.Text, out float rate))
            {
                _controller.SetScalingRate(rate);
            }
            else if (!_viewModel.FixedRate && TryParse(TextTime.Text, out float time) && time >= 0)
            {
                _controller.SetScalingTime(time);
            }
        }

        private static bool TryParse(string? text, out float value)
            => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

        private void ShowValueList(Button button, TextBox target, List<float> values, Action apply)
        {
            string[] items = [.. values.Select(value => value.ToString("0.#####"))];
            ListBox list = new()
            {
                ItemsSource = items,
                SelectedIndex = Array.IndexOf(items, target.Text),
                FontSize = 19 * _sizeFactor,
                MinWidth = 110 * _sizeFactor,
                MaxHeight = 330 * _sizeFactor,
            };
            Flyout flyout = new() { Content = list, Placement = PlacementMode.BottomEdgeAlignedRight };
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedItem is string text)
                {
                    target.Text = text;
                    apply();
                    flyout.Hide();
                }
            };
            flyout.ShowAt(button);
        }

        private void ShowHeightRangeMenu()
        {
            string userRange = $" ({_setting.MinHeight:0.##} ~ {_setting.MaxHeight:0.##}{_loc.LabelMeters})";
            ShowMenu(ButtonHeightRange,
            [
                MenuEntry(_loc.HeightRangeVRChatAvatar, () => SetHeightRange(HeightRange.Avatar, 0.2f, 5f), _heightRange == HeightRange.Avatar),
                MenuEntry(_loc.HeightRangeVRChatWorld, () => SetHeightRange(HeightRange.World, 0.1f, 100f), _heightRange == HeightRange.World),
                MenuEntry(_loc.HeightRangeAdvanced, () => SetHeightRange(HeightRange.Advanced, 0.05f, 3000f), _heightRange == HeightRange.Advanced),
                MenuEntry(_loc.HeightRangeLimit, () => SetHeightRange(HeightRange.Limit, 0.01f, 10000f), _heightRange == HeightRange.Limit),
                MenuEntry(_loc.HeightRangeUserSettings + userRange, () => SetHeightRange(HeightRange.UserSettings, _setting.MinHeight, _setting.MaxHeight), _heightRange == HeightRange.UserSettings),
                MenuEntry(_loc.HeightRangeSetUpper, () => SetHeightRange(HeightRange.None, _viewModel.MinEyeHeight, _viewModel.TargetEyeHeight)),
                MenuEntry(_loc.HeightRangeSetLower, () => SetHeightRange(HeightRange.None, _viewModel.TargetEyeHeight, _viewModel.MaxEyeHeight)),
            ]);
        }

        private void SetHeightRange(HeightRange range, float min, float max)
        {
            _heightRange = range;
            _controller.SetMinEyeHeight(min);
            _controller.SetMaxEyeHeight(max);
        }

        #endregion

        #region Scaling

        private void OnStartScaling(object? sender, RoutedEventArgs e)
        {
            ApplyHeightText();
            if (TryParse(TextHeight.Text, out float eyeHeight) && eyeHeight > 0)
            {
                _controller.StartScaling(_viewModel.IsMultiplier, _viewModel.FixedRate, eyeHeight,
                    TryParse(TextTime.Text, out float time) ? time : 0f,
                    TryParse(TextRate.Text, out float rate) ? rate : float.MaxValue);
            }
        }

        private void OnStopScaling(object? sender, RoutedEventArgs e) => _controller.StopScaling();

        private void OnResetHeight(object? sender, RoutedEventArgs e) => _controller.StartScalingByTime();

        private void OnHoldPressed(object? sender, PointerPressedEventArgs e)
        {
            if (_isHoldScaling || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            bool grow = sender == ButtonGrow;
            // Beyond the height range the limit is on the other side, and scaling would go the wrong way.
            if (grow ? _viewModel.CurrentEyeHeight >= _viewModel.MaxEyeHeight : _viewModel.CurrentEyeHeight <= _viewModel.MinEyeHeight) return;

            _isHoldScaling = true;
            _controller.StopScaling();
            if (grow) _controller.ScaleGrowUp(1f);
            else _controller.ScaleShrinkDown(1f);
        }

        private void EndHoldScaling()
        {
            if (!_isHoldScaling) return;
            _isHoldScaling = false;
            _controller.ScaleGrowUp(0f);
        }

        private void CreateValueButtons()
        {
            for (int i = 0; i < AbsoluteButtonCount + PercentButtonCount; i++)
            {
                int index = i;
                Button button = new();
                button.Click += (_, _) => OnValueButton(index);
                if (i < AbsoluteButtonCount)
                {
                    // Smallest values in the bottom row, as on Windows.
                    Grid.SetRow(button, 4 - i / 5);
                    Grid.SetColumn(button, i % 5);
                    PanelValues.Children.Add(button);
                }
                else
                {
                    Grid.SetRow(button, i - AbsoluteButtonCount);
                    PanelPercent.Children.Add(button);
                }
                _valueButtons.Add(button);
            }
            UpdateValueButtons();
        }

        private void UpdateValueButtons()
        {
            for (int i = 0; i < _valueButtons.Count && i < _setting.MenuScaleValueList.Count; i++)
            {
                float value = _setting.MenuScaleValueList[i];
                _valueButtons[i].Content = i < AbsoluteButtonCount
                    ? value.ToString("0.##") + (_viewModel.IsMultiplier ? "x" : "m")
                    : (value * 100).ToString("+0.##;-0.##;0") + "%";
            }
        }

        private void OnValueButton(int index)
        {
            if (index >= _setting.MenuScaleValueList.Count) return;
            float value = _setting.MenuScaleValueList[index];
            bool isMultiplier = _viewModel.IsMultiplier;
            if (index >= AbsoluteButtonCount)
            {
                // Relative to the current height, so the result is always in metres.
                value = _viewModel.CurrentEyeHeight * (1 + value);
                isMultiplier = false;
            }
            bool instant = CheckInstant.IsChecked == true;
            _controller.StartScaling(isMultiplier, !instant, value, -1, instant ? float.MaxValue : 2f);
        }

        #endregion

        #region Window

        private void SetLiteMode(bool lite)
        {
            _isLiteMode = lite;
            UpdateModeButton();
            PanelLite.IsVisible = lite;
            PanelStd.IsVisible = !lite;
        }

        private void UpdateModeButton() => ButtonLite.Content = _isLiteMode ? _loc.ButtonStd : _loc.ButtonLite;

        private void AttachTheme()
        {
            ButtonTheme.Click += (_, _) => SetTheme(ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark);
            ActualThemeVariantChanged += (_, _) => UpdateThemeIcon();
            UpdateThemeIcon();

            if (Application.Current?.PlatformSettings is IPlatformSettings settings)
            {
                _systemTheme = settings.GetColorValues().ThemeVariant;
                settings.ColorValuesChanged += OnSystemColorsChanged;
                Closed += (_, _) => settings.ColorValuesChanged -= OnSystemColorsChanged;
            }
        }

        // The colours follow the system until the button is used, and again after the next change of the system.
        private void OnSystemColorsChanged(object? sender, PlatformColorValues colors)
        {
            if (colors.ThemeVariant == _systemTheme) return;
            _systemTheme = colors.ThemeVariant;
            SetTheme(ThemeVariant.Default);
        }

        private static void SetTheme(ThemeVariant theme)
        {
            if (Application.Current is Application app) app.RequestedThemeVariant = theme;
        }

        private void UpdateThemeIcon()
        {
            IconSun.IsVisible = ActualThemeVariant == ThemeVariant.Dark;
            IconMoon.IsVisible = !IconSun.IsVisible;
        }

        private void SetWindowSize(double factor)
        {
            _sizeFactor = factor;
            ScaleRoot.LayoutTransform = new ScaleTransform(factor, factor);
        }

        private MenuItem MenuEntry(string text, Action action, bool isChecked = false)
        {
            MenuItem item = new()
            {
                Header = text,
                FontSize = 17 * _sizeFactor,
                Icon = isChecked ? new TextBlock { Text = "✓" } : null,
            };
            item.Click += (_, _) => action();
            return item;
        }

        private static void ShowMenu(Control target, MenuItem[] items)
            => new MenuFlyout { ItemsSource = items, Placement = PlacementMode.BottomEdgeAlignedLeft }.ShowAt(target);

        #endregion

        #region OSC and custom settings

        private void OnOscSetup(object? sender, RoutedEventArgs e)
        {
            bool ipValid = IPAddress.TryParse(_viewModel.IP, out IPAddress? ip);
            bool sendValid = ushort.TryParse(_viewModel.SendPort, out ushort sendPort) && sendPort > 0;
            bool receiveValid = (ushort.TryParse(_viewModel.ReceivePort, out ushort receivePort) && receivePort > 0) || _viewModel.RandomReceiverPort;
            TextIP.Classes.Set("invalid", !ipValid);
            TextSendPort.Classes.Set("invalid", !sendValid);
            TextReceivePort.Classes.Set("invalid", !receiveValid);
            ShowError(sendValid && receiveValid ? null : _loc.OscPortNumberError);
            if (!ipValid || !sendValid || !receiveValid) return;

            _setting.ServerOSC_IP = ip!;
            _setting.ServerOSC_SendPort = sendPort;
            _setting.ServerOSC_RandomReceiverPort = _viewModel.RandomReceiverPort;
            _setting.ServerOSC_ReceivePort = _viewModel.RandomReceiverPort ? 0 : receivePort;
            RunOsc(_controller.OSCSetup);
        }

        /// <summary>Starts or stops OSC and shows the error when the port cannot be opened.</summary>
        private void RunOsc(Action action)
        {
            ShowError(null);
            try
            {
                action();
            }
            catch (Exception ex)
            {
                _viewModel.IsOSCRunning = false;
                ShowError($"{_loc.OscPortOccupiedError} ({ex.Message})");
            }
            SyncFromViewModel(nameof(_viewModel.IsOSCRunning));
        }

        private void ShowError(string? message)
        {
            LabelError.Text = message;
            LabelError.IsVisible = message != null;
            ToolTip.SetTip(LabelError, message);
            PanelWarning.IsVisible = message == null;
            if (message != null)
            {
                DispatcherTimer.RunOnce(() => { if (LabelError.Text == message) ShowError(null); }, TimeSpan.FromSeconds(15));
            }
        }

        private static readonly FilePickerFileType[] SettingFileTypes =
            [new("Text (*.txt)") { Patterns = ["*.txt"], MimeTypes = ["text/plain"] }, FilePickerFileTypes.All];

        private async void OnImport(object? sender, RoutedEventArgs e)
        {
            try
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    FileTypeFilter = SettingFileTypes,
                    SuggestedStartLocation = await GetSettingFolder(),
                });
                if (files.Count > 0 && files[0].TryGetLocalPath() is string path)
                {
                    ImportSetting(path);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private async void OnExport(object? sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppEnvironment.ConfigDirectory);
                var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    SuggestedFileName = AppEnvironment.SettingFileName,
                    DefaultExtension = "txt",
                    FileTypeChoices = SettingFileTypes,
                    SuggestedStartLocation = await GetSettingFolder(),
                });
                if (file?.TryGetLocalPath() is string path)
                {
                    ExportSetting(path);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private Task<IStorageFolder?> GetSettingFolder()
            => StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(AppEnvironment.FindSettingFile())!);

        public void ImportSetting(string path)
        {
            ShowError(null);
            // The shared importer ignores I/O errors, so check that the file is readable first.
            using (File.OpenRead(path)) { }
            Controller_ScalerSetting.ImportCustomSetting(_setting, path);

            _viewModel.IP = _setting.ServerOSC_IP.ToString();
            _viewModel.SendPort = _setting.ServerOSC_SendPort.ToString();
            _viewModel.ReceivePort = _setting.ServerOSC_ReceivePort.ToString();
            _viewModel.RandomReceiverPort = _setting.ServerOSC_RandomReceiverPort;
            ReplaceItems(_viewModel.TargetEyeHeightList, _setting.FormTargetEyeHeightList);
            ReplaceItems(_viewModel.ScalingRateDefaultList, _setting.FormScalingRateList);
            ReplaceItems(_viewModel.ScalingTimeDefaultList, _setting.FormScalingTimeList);
            _viewModel.TargetEyeHeight = _setting.FormTargetEyeHeight;
            _viewModel.ScalingRate = _setting.FormScalingRate;
            _viewModel.ScalingTime = _setting.FormScalingTime;
            _viewModel.FixedRate = _setting.FormFixedRate;
            _viewModel.AutoAbort = _setting.FormAutoAbort;
            SetHeightRange(HeightRange.UserSettings, _setting.MinHeight, _setting.MaxHeight);
            UpdateValueButtons();
            _controller.InitMenuScaleValueList();
        }

        public void ExportSetting(string path)
        {
            ShowError(null);
            _setting.FormScalingTime = _viewModel.ScalingTime;
            _setting.FormScalingRate = _viewModel.ScalingRate;
            _setting.MaxHeight = _viewModel.MaxEyeHeight;
            _setting.MinHeight = _viewModel.MinEyeHeight;
            _setting.FormFixedRate = _viewModel.FixedRate;
            _setting.FormAutoAbort = _viewModel.AutoAbort;
            // The shared exporter ignores I/O errors, so check that the file is writable first.
            using (File.Open(path, FileMode.OpenOrCreate, FileAccess.Write)) { }
            Controller_ScalerSetting.ExportCustomSetting(_setting, path, Version);
        }

        private static void ReplaceItems(List<float> target, List<float> source)
        {
            target.Clear();
            target.AddRange(source);
        }

        #endregion
    }
}
