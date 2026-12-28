using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Widget;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC_Android
{
    /// <summary>Starts the background service and shows its state. The service keeps running when this window closes.</summary>
    [Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask, ExcludeFromRecents = true, Theme = "@android:style/Theme.Material.Dialog")]
    public class MainActivity : Activity
    {
        private const int RefreshMilliseconds = 500;
        private readonly Handler _handler = new(Looper.MainLooper!);
        private TextView? _status;
        private TextView? _connection;
        private bool _wasRunning = false;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            SetContentView(Resource.Layout.main);
            SetFinishOnTouchOutside(false);
            _status = FindViewById<TextView>(Resource.Id.status);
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

            FindViewById<Button>(Resource.Id.keep_running)!.Click += (_, _) => Finish();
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
                // Closed together with VRChat or from the notification.
                Finish();
                return;
            }
            _wasRunning = service != null;
            ViewModel_Scaler? viewModel = service?.ViewModel;
            SetText(_status, service?.StatusText ?? GetString(Resource.String.starting));
            SetText(_connection, GetString(Resource.String.connection,
                new Java.Lang.String(viewModel?.IP ?? "-"), new Java.Lang.String(viewModel?.SendPort ?? "-"), new Java.Lang.String(viewModel?.ReceivePort ?? "-")));
            _handler.PostDelayed(Refresh, RefreshMilliseconds);
        }

        private static void SetText(TextView? view, string text)
        {
            if (view != null && view.Text != text) view.Text = text;
        }
    }
}