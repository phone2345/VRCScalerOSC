using System.ComponentModel;
using System.Globalization;
using Android.App;
using Android.Content;
using Android.Net;
using Android.Net.Wifi;
using Android.OS;
using Android.Util;
using VRCScalerOSC.Controller;
using VRCScalerOSC.Model;
using VRCScalerOSC.Service;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC_Android
{
    /// <summary>
    /// Runs the scaler while VRChat is in front. It is controlled by the avatar menu parameters.
    /// The window only sets the height limits and scales back to the default height.
    /// </summary>
    [Service(Exported = false, ForegroundServiceType = Android.Content.PM.ForegroundService.TypeConnectedDevice)]
    public class ScalerService : Service
    {
        private const string Tag = "VRCScalerOSC";
        private const string ChannelId = "scaler";
        private const string SettingFileName = "VRCScalerOSC.Setting.txt";
        private const int NotificationId = 1;
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2);
        /// <summary>How long VRChat's port has to refuse connections before VRChat counts as closed. A suspended VRChat does not refuse them.</summary>
        private static readonly TimeSpan ClosedDelay = TimeSpan.FromSeconds(5);
        /// <summary>Used when OSCQuery has not found VRChat: it sends nothing while the player stands still.</summary>
        private static readonly TimeSpan SilenceDelay = TimeSpan.FromSeconds(30);
        /// <summary>How long a VRChat that runs may send nothing at all before the player is told to restart it. Loading takes a while.</summary>
        private static readonly TimeSpan NoDataDelay = TimeSpan.FromSeconds(30);

        // Held while the controller is started, stopped or used: the window, the network callback and the system call from different threads.
        private readonly Lock _lock = new();
        private Controller_Scaler? _controller;
        private PowerManager.WakeLock? _wakeLock;
        private WifiManager.MulticastLock? _multicastLock;
        private NetworkCallback? _networkCallback;
        private readonly CancellationTokenSource _watchCancel = new();
        private volatile bool _hasTracking = false;
        private volatile bool _hasData = false;
        private volatile bool _isNoData = false;
        private volatile bool _closedWithVRChat = false;
        private int _connected = 0;
        private volatile bool _destroyed = false;
        private long _lastPacketTime = long.MinValue / 2;

        /// <summary>The running service, or null.</summary>
        public static ScalerService? Current { get; private set; }

        public string StatusText { get; private set; } = "";
        /// <summary>The VRChat setting the player may still have to turn on, or an empty text.</summary>
        public string HintText =>
            _controller?.ViewModelScaler.IsOSCRunning != true ? ""
            : !IsConnected ? GetString(Resource.String.hint_osc)
            // Without any data VRChat is still loading, or the status tells what to do.
            : _hasData && !_hasTracking ? GetString(Resource.String.hint_tracking)
            : "";
        private bool IsConnected => Volatile.Read(ref _connected) == 1;
        public ViewModel_Scaler? ViewModel => _controller?.ViewModelScaler;

        public override IBinder? OnBind(Intent? intent) => null;

        public override void OnCreate()
        {
            base.OnCreate();
            // A precaution against text searches with the rules of the system language: with Thai they crashed the OSCQuery library used before.
            // The texts of the window are not affected, Android chooses them.
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            NotificationManager?.CreateNotificationChannel(new NotificationChannel(ChannelId, GetString(Resource.String.app_name), NotificationImportance.Low));
            StatusText = GetString(Resource.String.starting);
            StartForeground(NotificationId, CreateNotification(StatusText));
            Current = this;

            _wakeLock = (GetSystemService(PowerService) as PowerManager)?.NewWakeLock(WakeLockFlags.Partial, Tag);
            _wakeLock?.Acquire();
            // Without this lock Android drops the multicast packets OSCQuery is discovered with.
            _multicastLock = (GetSystemService(WifiService) as WifiManager)?.CreateMulticastLock(Tag);
            _multicastLock?.Acquire();

            // OSCQuery must follow the network: it is the only way VRChat learns to send the controller
            // positions, and Wi-Fi may be off when the headset wakes up.
            _networkCallback = new NetworkCallback(() => Task.Run(RefreshNetwork));
            (GetSystemService(ConnectivityService) as ConnectivityManager)?.RegisterDefaultNetworkCallback(_networkCallback);
            _ = Task.Run(WatchVRChat);
        }

        public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
        {
            // Network access is not allowed on the main thread.
            Task.Run(StartScaler);
            return StartCommandResult.Sticky;
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            _watchCancel.Cancel();
            if (_networkCallback != null)
            {
                (GetSystemService(ConnectivityService) as ConnectivityManager)?.UnregisterNetworkCallback(_networkCallback);
            }
            Task.Run(() =>
            {
                lock (_lock)
                {
                    _destroyed = true;
                    // VRChat goes on sending, see PortKeeper. That does not matter when it was closed.
                    if (!_closedWithVRChat && _controller?.ViewModelScaler.IsOSCRunning == true)
                    {
                        PortKeeper.Keep(_controller.CustomSetting.ServerOSC_ReceivePort);
                    }
                    _controller?.OSCStop();
                }
            }).Wait(TimeSpan.FromSeconds(3));
            if (_multicastLock?.IsHeld == true) _multicastLock.Release();
            if (_wakeLock?.IsHeld == true) _wakeLock.Release();
            base.OnDestroy();
        }

        private void StartScaler()
        {
            lock (_lock)
            {
                if (_destroyed || _controller?.ViewModelScaler.IsOSCRunning == true)
                {
                    return;
                }
                try
                {
                    if (_controller == null)
                    {
                        _controller = new Controller_Scaler(LoadSetting(), new ViewModel_Scaler());
                        _controller.ViewModelScaler.PropertyChanged += ViewModel_PropertyChanged;
                    }
                    if (_controller.CustomSetting.ServerOSC_RandomReceiverPort)
                    {
                        // The port VRChat may still send to, otherwise choose one, also when the last start failed.
                        _controller.CustomSetting.ServerOSC_ReceivePort = PortKeeper.Port;
                    }
                    _controller.OSCSetup();
                    PortKeeper.Release();
                    _controller.OSCDataReceived += Controller_OSCDataReceived;
                    ShowStatus();
                }
                catch (Exception ex)
                {
                    Log.Error(Tag, ex.ToString());
                    // Opening the app again retries.
                    SetStatus(GetString(Resource.String.failed, new Java.Lang.String(ex.Message)));
                }
            }
        }

        /// <summary>
        /// The setting file has the format of the desktop versions and can be edited over USB in
        /// Android/data/com.phone2345.vrcscalerosc/files.
        /// </summary>
        private ScalerSetting LoadSetting()
        {
            // Receives on a random port from 9010 to 9100, so that other OSC applications can use 9001.
            // VRChat learns the port through OSCQuery.
            ScalerSetting setting = new();
            try
            {
                if (File.Exists(SettingPath))
                {
                    Controller_ScalerSetting.ImportCustomSetting(setting, SettingPath);
                }
                else
                {
                    SaveSetting(setting);
                }
            }
            catch (Exception ex)
            {
                Log.Warn(Tag, $"Setting file: {ex.Message}");
            }
            return setting;
        }

        private string SettingPath => Path.Combine((GetExternalFilesDir(null) ?? FilesDir!).AbsolutePath, SettingFileName);

        private void SaveSetting(ScalerSetting setting) =>
            Controller_ScalerSetting.ExportCustomSetting(setting, SettingPath, ViewModel_Scaler.AppVersion.ToString(3));

        /// <summary>Uses the height limits at once and keeps them for the next start.</summary>
        public void SetHeightRange(float min, float max)
        {
            // Network access is not allowed on the main thread.
            Task.Run(() =>
            {
                lock (_lock)
                {
                    if (_destroyed || _controller == null)
                    {
                        return;
                    }
                    try
                    {
                        _controller.SetMinEyeHeight(min);
                        _controller.SetMaxEyeHeight(max);
                        _controller.CustomSetting.MinHeight = _controller.ViewModelScaler.MinEyeHeight;
                        _controller.CustomSetting.MaxHeight = _controller.ViewModelScaler.MaxEyeHeight;
                        SaveSetting(_controller.CustomSetting);
                        Log.Info(Tag, FormattableString.Invariant($"Height limits: {_controller.CustomSetting.MinHeight} to {_controller.CustomSetting.MaxHeight} m"));
                    }
                    catch (Exception ex)
                    {
                        Log.Error(Tag, ex.ToString());
                    }
                }
            });
        }

        /// <summary>Scales to the height the avatar was uploaded with, like the button of the desktop versions.</summary>
        public void ResetHeight()
        {
            // Network access is not allowed on the main thread.
            Task.Run(() =>
            {
                lock (_lock)
                {
                    // The height is not known before the avatar has loaded.
                    if (_destroyed || _controller?.ViewModelScaler.IsInitialized != true)
                    {
                        return;
                    }
                    try
                    {
                        _controller.StartScalingByTime();
                    }
                    catch (Exception ex)
                    {
                        Log.Error(Tag, ex.ToString());
                    }
                }
            });
        }

        private void RefreshNetwork()
        {
            lock (_lock)
            {
                if (_destroyed || _controller?.ViewModelScaler.IsOSCRunning != true)
                {
                    return;
                }
                Log.Info(Tag, "Network changed, OSCQuery is announced again");
                _controller.RefreshOSCQuery();
            }
        }

        /// <summary>Keeps the shown connection up to date and closes the app after VRChat, if that is wanted.</summary>
        private async Task WatchVRChat()
        {
            bool wasFound = false;
            long lastSeen = 0;
            TimeSpan noDataTime = TimeSpan.Zero;
            try
            {
                while (true)
                {
                    await Task.Delay(CheckInterval, _watchCancel.Token);
                    if (_controller?.ViewModelScaler.IsOSCRunning != true)
                    {
                        continue;
                    }
                    long now = System.Environment.TickCount64;
                    bool isRunning = _controller.IsVRChatRunning();
                    if (isRunning)
                    {
                        wasFound = true;
                        lastSeen = now;
                    }
                    // Packets count as well, because the menu also works when OSCQuery has not found VRChat.
                    lastSeen = Math.Max(lastSeen, Interlocked.Read(ref _lastPacketTime));
                    bool isGone = now - lastSeen >= (wasFound ? ClosedDelay : SilenceDelay).TotalMilliseconds;
                    if (isRunning)
                    {
                        SetConnected();
                        // VRChat sends nothing while the headset sleeps.
                        if (!_hasData && (GetSystemService(PowerService) as PowerManager)?.IsInteractive == true)
                        {
                            noDataTime += CheckInterval;
                            _isNoData = noDataTime >= NoDataDelay;
                        }
                    }
                    else if (isGone)
                    {
                        Interlocked.Exchange(ref _connected, 0);
                        _hasTracking = false;
                        _hasData = false;
                        _isNoData = false;
                        noDataTime = TimeSpan.Zero;
                        if (wasFound && AppPreferences.GetAutoClose(this))
                        {
                            _closedWithVRChat = true;
                            Log.Info(Tag, "VRChat was closed, closing too");
                            await SoundCue.PlayClosed(this);
                            StopSelf();
                            return;
                        }
                        wasFound = false;
                    }
                    ShowStatus();
                }
            }
            catch (System.OperationCanceledException)
            {
            }
        }

        private void Controller_OSCDataReceived(Service_VRCOSCProtocols? service, OSCData data)
        {
            Interlocked.Exchange(ref _lastPacketTime, System.Environment.TickCount64);
            _hasData = true;
            SetConnected();
            if (_isNoData)
            {
                _isNoData = false;
                ShowStatus();
            }
            if (!_hasTracking && data.IsVRSystem)
            {
                _hasTracking = true;
                ShowStatus();
            }
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewModel_Scaler.IsInitialized))
            {
                if (_controller?.ViewModelScaler.IsInitialized == true) SetConnected();
                ShowStatus();
            }
        }

        private void ShowStatus()
        {
            if (_controller == null) return;
            SetStatus(IsConnected
                ? GetString(_isNoData && !_hasData ? Resource.String.no_data : _hasTracking ? Resource.String.ready_tracking : Resource.String.ready)
                : GetString(Resource.String.waiting, new Java.Lang.String(_controller.ViewModelScaler.ReceivePort ?? "")));
        }

        /// <summary>Plays the sound once for every connection, not for every avatar or world.</summary>
        private void SetConnected()
        {
            if (_destroyed || Interlocked.Exchange(ref _connected, 1) == 1)
            {
                return;
            }
            ShowStatus();
            _ = SoundCue.PlayConnected(this);
        }

        private void SetStatus(string text)
        {
            if (StatusText == text) return;
            StatusText = text;
            Log.Info(Tag, text);
            UpdateNotification(text);
        }

        private NotificationManager? NotificationManager => GetSystemService(NotificationService) as NotificationManager;

        private void UpdateNotification(string text)
        {
            if (!_destroyed) NotificationManager?.Notify(NotificationId, CreateNotification(text));
        }

        private Notification CreateNotification(string text)
        {
            // No stop button here: it was the only action, and touching the notification on a Quest closed the app by accident.
            PendingIntent? open = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable);
            return new Notification.Builder(this, ChannelId)
                .SetContentTitle(GetString(Resource.String.app_name))!
                .SetContentText(text)!
                .SetSmallIcon(Android.Resource.Drawable.IcMenuZoom)!
                .SetOngoing(true)!
                .SetContentIntent(open)!
                .Build()!;
        }

        private sealed class NetworkCallback(Action changed) : ConnectivityManager.NetworkCallback
        {
            // Sent once for every new network, after its addresses are known, and when they change.
            public override void OnLinkPropertiesChanged(Network network, LinkProperties linkProperties) => changed();
        }
    }
}