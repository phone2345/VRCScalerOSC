using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using System.Globalization;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC_Android
{
    /// <summary>Starts the background service and shows its state. The service keeps running when this window closes.</summary>
    [Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask, ExcludeFromRecents = true, Theme = "@android:style/Theme.Material.Dialog", WindowSoftInputMode = SoftInput.StateHidden | SoftInput.AdjustResize)]
    public class MainActivity : Activity
    {
        private const int RefreshMilliseconds = 500;
        // The limits of the core, see Controller_Scaler.SetMinEyeHeight and SetMaxEyeHeight.
        private const float LowestHeight = 0.01f;
        private const float MiddleHeight = 1f;
        private const float HighestHeight = 10000f;
        private readonly Handler _handler = new(Looper.MainLooper!);
        private TextView? _status;
        private TextView? _hint;
        private TextView? _connection;
        private EditText? _minHeight;
        private EditText? _maxHeight;
        private Button? _applyHeight;
        private Button? _resetHeight;
        /// <summary>The limits last written into the fields. What the player types is replaced only when the limits change.</summary>
        private (float Min, float Max)? _shownRange;
        private bool _wasRunning = false;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            SetContentView(Resource.Layout.main);
            // Shows which build is installed, for example v1.5.0 (10503).
            PackageInfo? package = PackageManager?.GetPackageInfo(PackageName!, 0);
            Title = $"{GetString(Resource.String.app_name)} v{package?.VersionName} ({package?.LongVersionCode})";
            SetFinishOnTouchOutside(false);
            _status = FindViewById<TextView>(Resource.Id.status);
            _hint = FindViewById<TextView>(Resource.Id.hint);
            _connection = FindViewById<TextView>(Resource.Id.connection);

            CheckBox autoClose = FindViewById<CheckBox>(Resource.Id.auto_close)!;
            autoClose.Checked = AppPreferences.GetAutoClose(this);
            autoClose.CheckedChange += (_, e) => AppPreferences.SetAutoClose(this, e.IsChecked);

            CheckBox sound = FindViewById<CheckBox>(Resource.Id.sound)!;
            sound.Checked = AppPreferences.GetSound(this);
            sound.CheckedChange += (_, e) =>
            {
                AppPreferences.SetSound(this, e.IsChecked);
                // Lets the player hear what was turned on.
                _ = SoundCue.PlayConnected(this);
            };

            _minHeight = FindViewById<EditText>(Resource.Id.min_height)!;
            _maxHeight = FindViewById<EditText>(Resource.Id.max_height)!;
            _applyHeight = FindViewById<Button>(Resource.Id.apply_height)!;
            _applyHeight.Click += (_, _) => ApplyHeightRange();
            _maxHeight.EditorAction += (_, e) =>
            {
                // Keeps the keyboard open when a number is not allowed.
                e.Handled = e.ActionId == ImeAction.Done && !ApplyHeightRange();
            };

            _resetHeight = FindViewById<Button>(Resource.Id.reset_height)!;
            _resetHeight.Click += (_, _) => ScalerService.Current?.ResetHeight();

            FindViewById<Button>(Resource.Id.keep_running)!.Click += (_, _) =>
            {
                // Numbers that were typed but not applied yet are not lost.
                if (!IsHeightRangeEdited() || ApplyHeightRange()) Finish();
            };
            FindViewById<Button>(Resource.Id.close)!.Click += (_, _) =>
            {
                StopService(new Intent(this, typeof(ScalerService)));
                Toast.MakeText(this, Resource.String.closed, ToastLength.Short)?.Show();
                Finish();
            };
            // Does nothing when it is running, and tries again when OSC could not start.
            StartForegroundService(new Intent(this, typeof(ScalerService)));
        }

        protected override void OnResume()
        {
            base.OnResume();
            Refresh();
        }

        protected override void OnPause()
        {
            _handler.RemoveCallbacksAndMessages(null);
            base.OnPause();
        }

        private void Refresh()
        {
            ScalerService? service = ScalerService.Current;
            if (service == null && _wasRunning)
            {
                // Closed together with VRChat.
                Finish();
                return;
            }
            _wasRunning = service != null;
            ViewModel_Scaler? viewModel = service?.ViewModel;
            SetText(_status, service?.StatusText ?? GetString(Resource.String.starting));
            ShowHint(service?.HintText ?? "");
            SetText(_connection, GetString(Resource.String.connection,
                new Java.Lang.String(viewModel?.IP ?? "-"), new Java.Lang.String(viewModel?.SendPort ?? "-"), new Java.Lang.String(viewModel?.ReceivePort ?? "-")));
            ShowHeightRange(viewModel);
            // The default height is known only after the avatar has loaded.
            if (_resetHeight != null) _resetHeight.Enabled = viewModel is { IsOSCRunning: true, IsInitialized: true };
            _handler.PostDelayed(Refresh, RefreshMilliseconds);
        }

        /// <summary>Takes no space when there is nothing to do.</summary>
        private void ShowHint(string text)
        {
            SetText(_hint, text);
            if (_hint != null) _hint.Visibility = text.Length == 0 ? ViewStates.Gone : ViewStates.Visible;
        }

        /// <summary>The avatar menu can change the limits too.</summary>
        private void ShowHeightRange(ViewModel_Scaler? viewModel)
        {
            if (_minHeight == null || _maxHeight == null || _applyHeight == null) return;
            _minHeight.Enabled = _maxHeight.Enabled = _applyHeight.Enabled = viewModel != null;
            if (viewModel == null) return;
            (float Min, float Max) range = (viewModel.MinEyeHeight, viewModel.MaxEyeHeight);
            if (_shownRange == range) return;
            _shownRange = range;
            _minHeight.Text = FormatHeight(range.Min);
            _maxHeight.Text = FormatHeight(range.Max);
            _minHeight.Error = _maxHeight.Error = null;
        }

        private bool IsHeightRangeEdited() =>
            _shownRange is { } range && (_minHeight?.Text != FormatHeight(range.Min) || _maxHeight?.Text != FormatHeight(range.Max));

        /// <summary>Returns false and marks the field when a number is not allowed.</summary>
        private bool ApplyHeightRange()
        {
            bool isMinValid = TryReadHeight(_minHeight, LowestHeight, MiddleHeight, out float min);
            bool isMaxValid = TryReadHeight(_maxHeight, MiddleHeight, HighestHeight, out float max);
            if (!isMinValid || !isMaxValid)
            {
                (isMinValid ? _maxHeight : _minHeight)?.RequestFocus();
                return false;
            }
            if (ScalerService.Current is not { } service) return false;
            service.SetHeightRange(min, max);
            // The keyboard covers the buttons below.
            (GetSystemService(InputMethodService) as InputMethodManager)?.HideSoftInputFromWindow(_minHeight?.WindowToken, HideSoftInputFlags.None);
            Toast.MakeText(this, Resource.String.height_applied, ToastLength.Short)?.Show();
            return true;
        }

        private bool TryReadHeight(EditText? field, float lowest, float highest, out float height)
        {
            bool isValid = float.TryParse(field?.Text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out height)
                && height >= lowest && height <= highest;
            if (field != null)
            {
                field.Error = isValid ? null : GetString(Resource.String.height_invalid,
                    new Java.Lang.String(FormatHeight(lowest)), new Java.Lang.String(FormatHeight(highest)));
            }
            return isValid;
        }

        private static string FormatHeight(float height) => height.ToString("0.###", CultureInfo.InvariantCulture);

        private static void SetText(TextView? view, string text)
        {
            if (view != null && view.Text != text) view.Text = text;
        }
    }
}