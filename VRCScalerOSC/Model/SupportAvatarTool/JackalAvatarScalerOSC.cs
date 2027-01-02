using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using VRCScalerOSC.Controller;
using VRCScalerOSC.Service;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC.Model.SupportAvatarTool
{
    /// <summary>
    /// Compatibility with the avatar parameters of Jackal Scaling System V1.4.5 by Space Jackal, included with the author's consent.
    /// It takes the place of the JackalOSC application, do not run both at the same time.
    /// The older version without OSC is handled by <see cref="JackalAvatarScalerV3"/>.
    /// </summary>
    internal class JackalAvatarScalerOSC(Controller_Scaler controller, ViewModel_Scaler viewModel) : SupportAvatarTool
    {
        private const string ParameterPath = "/avatar/parameters/";
        private const string ScalePath = ParameterPath + "JackalOSCScale";
        private const string IsGrowingPath = ParameterPath + "JackalOSCIsGrowing";
        private const string IsShrinkingPath = ParameterPath + "JackalOSCIsShrinking";

        private const int MaxPulseCount = 10;
        private const int RemoteDefaultIndex = 5;
        private const int RemoteDurationIndex = 3;
        /// <summary>Part of every pulse in which the height rests, otherwise the pulses would blend together.</summary>
        private const float PulseRestRatio = 0.2f;

        // Eye height in meters. Index 0 is the default height of the avatar.
        private static readonly float[] _scaleHeights = [
            0f, 0.01f, 0.025f, 0.05f, 0.1f, 0.2f, 0.4f, 0.6f, 0.8f, 2f,
            2.5f, 3f, 4f, 5f, 7.5f, 10f, 12.5f, 15f, 20f, 25f,
            30f, 50f, 75f, 100f, 150f, 200f, 300f, 400f, 500f, 750f,
            1000f, 1500f, 2000f, 3000f, 4000f, 5000f, 6000f, 8000f, 10000f];
        // Seconds per pulse.
        private static readonly float[] _durations = [0f, 3f, 5f, 10f, 30f, 60f, 120f, 180f, 300f, 600f];
        // Meters to add. Index 1 doubles and index 2 halves the height.
        private static readonly float[] _fineTuneOffsets = [
            0f, 0f, 0f, 0.01f, 0.05f, 0.25f, 1f, 5f, 25f,
            -0.01f, -0.05f, -0.25f, -1f, -5f, -25f];
        // Index of the size remote => index of the fine tune.
        private static readonly int[] _remoteFineTuneIndexes = [14, 13, 12, 11, 2, 1, 5, 6, 7, 8];

        private int _durationIndex;
        private int _pulseCount = 1;
        private int _remoteIndex = RemoteDefaultIndex;
        // The index sent by this application, to tell its echo from a command.
        private int _lastSentScaleIndex = -1;
        // What the avatar was told last: 1 growing, -1 shrinking, 0 neither.
        private int _direction;
        private volatile bool _allowExternal;
        private volatile bool _isExternalRunning;
        // The sequence that is running. It is also its identity: only the one stored here may report its end.
        private CancellationTokenSource? _sequence;
        private CancellationTokenSource? _constantSequence;

        /// <summary>Registers the settings and the commands of the menu.</summary>
        public override void InitOSCFunctions(OscEventCollection functions)
        {
            #region Settings, also read while the avatar is loading
            functions.AddEvent(ParameterPath + "JackalOSCScaleSpeed", (isInitialized, service, data) =>
            {
                if (data.ValueI is int index && index >= 0 && index < _durations.Length)
                {
                    _durationIndex = index;
                }
            });
            functions.AddEvent(ParameterPath + "JackalOSCPulses", (isInitialized, service, data) =>
            {
                if (data.ValueI is int index && index >= 0 && index < MaxPulseCount)
                {
                    _pulseCount = index + 1;
                }
            });
            functions.AddEvent(ParameterPath + "JackalOSCAllowExternal", (isInitialized, service, data) =>
            {
                _allowExternal = data.ValueB ?? false;
                if (!_allowExternal)
                {
                    StopConstantScaling(service);
                }
            });
            functions.AddEvent(ParameterPath + "ScaleRemoteIncrementIndex", (isInitialized, service, data) =>
            {
                if (data.ValueI is int index)
                {
                    _remoteIndex = index;
                }
            });
            #endregion

            #region Commands
            functions.AddEvent(ScalePath, (isInitialized, service, data) =>
            {
                if (!isInitialized || data.ValueI is not int index || index == _lastSentScaleIndex)
                {
                    return; // The avatar repeats the index sent by SendClosestScaleIndex, that is not a command.
                }
                _lastSentScaleIndex = -1;
                if (index >= 0 && index < _scaleHeights.Length)
                {
                    float height = index == 0 ? viewModel.AvatarDefaultEyeHeight : _scaleHeights[index];
                    StartSequence(service, height, _durationIndex, _pulseCount, false);
                }
            });
            functions.AddEvent(ParameterPath + "JackalOSCFavSize", (isInitialized, service, data) =>
            {
                if (isInitialized && data.ValueI is int slot && TryGetFavorite(slot, out float height))
                {
                    StartSequence(service, height, _durationIndex, _pulseCount, true);
                }
            });
            functions.AddEvent(ParameterPath + "JackalOSCFineTune", (isInitialized, service, data) =>
            {
                if (isInitialized && data.ValueI is int index)
                {
                    FineTune(service, index, _durationIndex);
                }
            });
            functions.AddEvent(ParameterPath + "ScaleRemoteSend", (isInitialized, service, data) =>
            {
                if (isInitialized && data.ValueB == true && _remoteIndex >= 0 && _remoteIndex < _remoteFineTuneIndexes.Length)
                {
                    FineTune(service, _remoteFineTuneIndexes[_remoteIndex], RemoteDurationIndex);
                }
            });
            functions.AddEvent(ParameterPath + "JackalOSCCancel", (isInitialized, service, data) =>
            {
                if (isInitialized && data.ValueB == true)
                {
                    CancelSequence(service);
                    controller.StopScaling();
                }
            });
            #endregion
        }

        /// <summary>
        /// External commands are sent by contacts and carry their values in the address:
        /// <para>JackalOSCExternalMultiplier/{multiplier}/{duration index}/{pulses}</para>
        /// <para>JackalOSCExternalDirectSize/{meters}/{duration index}/{pulses}</para>
        /// <para>JackalOSCExternalConstant/{rate per second}</para>
        /// <para>JackalOSCExternalCancel</para>
        /// </summary>
        public override Action<bool, Service_VRCOSCProtocols?, OSCData>? TryAddNewFunction(OSCData initialData)
        {
            if (!initialData.Addr.StartsWith(ParameterPath + "JackalOSCExternal", StringComparison.Ordinal))
            {
                return null;
            }
            string[] parts = initialData.Addr[ParameterPath.Length..].ToString().Split('/', StringSplitOptions.RemoveEmptyEntries);
            switch (parts[0])
            {
                case "JackalOSCExternalMultiplier":
                    if (TryParseExternal(parts, out float multiplier, out int duration, out int pulses) && multiplier <= 100f)
                    {
                        return (isInitialized, service, data) =>
                        {
                            // Several contacts can be touched at once, only the first multiplier counts.
                            if (isInitialized && _allowExternal && data.ValueB == true && !_isExternalRunning)
                            {
                                StartSequence(service, viewModel.CurrentEyeHeight * multiplier, duration, pulses, true, true);
                            }
                        };
                    }
                    break;
                case "JackalOSCExternalDirectSize":
                    if (TryParseExternal(parts, out float height, out int directDuration, out int directPulses))
                    {
                        return (isInitialized, service, data) =>
                        {
                            if (isInitialized && _allowExternal && data.ValueB == true)
                            {
                                StartSequence(service, height, directDuration, directPulses, true, true);
                            }
                        };
                    }
                    break;
                case "JackalOSCExternalConstant":
                    if (parts.Length >= 2 && TryParseFloat(parts[1], out float rate) && rate >= 0.5f && rate <= 2f)
                    {
                        return (isInitialized, service, data) =>
                        {
                            if (data.ValueB != true)
                            {
                                StopConstantScaling(service);
                            }
                            else if (isInitialized && _allowExternal)
                            {
                                StartConstantScaling(service, rate);
                            }
                        };
                    }
                    break;
                case "JackalOSCExternalCancel":
                    return (isInitialized, service, data) =>
                    {
                        if (isInitialized && _allowExternal && data.ValueB == true)
                        {
                            CancelSequence(service);
                            controller.StopScaling();
                        }
                    };
            }
            return null;
        }

        /// <summary>Called when the avatar changes and when OSC stops.</summary>
        public override void ResetOSCControlValues(Service_VRCOSCProtocols? service)
        {
            if (CancelSequence(service))
            {
                controller.StopScaling();
            }
            _durationIndex = 0;
            _pulseCount = 1;
            _remoteIndex = RemoteDefaultIndex;
            _lastSentScaleIndex = -1;
            _allowExternal = false;
        }

        #region Scaling
        /// <summary>Changes the current height by an entry of the fine tune menu: double, half or some meters more or less.</summary>
        private void FineTune(Service_VRCOSCProtocols? service, int index, int durationIndex)
        {
            if (index <= 0 || index >= _fineTuneOffsets.Length)
            {
                return; // 0 is sent when the menu button is released.
            }
            float height = index switch
            {
                1 => viewModel.CurrentEyeHeight * 2f,
                2 => viewModel.CurrentEyeHeight / 2f,
                _ => viewModel.CurrentEyeHeight + _fineTuneOffsets[index],
            };
            StartSequence(service, height, durationIndex, _pulseCount, true);
        }

        /// <summary>Goes to the height in pulses with a rest between them. A new sequence replaces the previous one.</summary>
        private void StartSequence(Service_VRCOSCProtocols? service, float height, int durationIndex, int pulseCount, bool syncScaleIndex, bool isExternal = false)
        {
            CancellationTokenSource sequence = ReplaceSequence(isExternal);
            height = ClampHeight(height);
            _ = RunSequenceAsync(service, sequence, height, _durations[durationIndex], pulseCount, syncScaleIndex);
        }

        /// <summary>Starts to scale at a fixed rate. A rate of 1 does nothing.</summary>
        private void StartConstantScaling(Service_VRCOSCProtocols? service, float rate)
        {
            if (MathF.Abs(rate - 1f) < 0.001f)
            {
                return;
            }
            CancellationTokenSource sequence = ReplaceSequence(true);
            _constantSequence = sequence;
            _ = RunConstantAsync(service, sequence, rate);
        }

        /// <summary>Stops the scaling at a fixed rate, but not another sequence that has replaced it.</summary>
        private void StopConstantScaling(Service_VRCOSCProtocols? service)
        {
            CancellationTokenSource? constantSequence = Interlocked.Exchange(ref _constantSequence, null);
            if (constantSequence != null && ReferenceEquals(_sequence, constantSequence))
            {
                CancelSequence(service);
                controller.StopScaling();
                SendClosestScaleIndex(service, viewModel.CurrentEyeHeight);
            }
        }

        /// <summary>Cancels the running sequence and makes a new one the current one.</summary>
        private CancellationTokenSource ReplaceSequence(bool isExternal)
        {
            CancellationTokenSource sequence = new();
            Interlocked.Exchange(ref _sequence, sequence)?.Cancel();
            _isExternalRunning = isExternal;
            return sequence;
        }

        /// <summary>Cancels the running sequence. Returns false when there was none.</summary>
        private bool CancelSequence(Service_VRCOSCProtocols? service)
        {
            CancellationTokenSource? sequence = Interlocked.Exchange(ref _sequence, null);
            sequence?.Cancel();
            _isExternalRunning = false;
            SendDirection(service, 0);
            return sequence != null;
        }

        /// <summary>Runs the pulses of a sequence one after the other, see <see cref="StartSequence"/>.</summary>
        private async Task RunSequenceAsync(Service_VRCOSCProtocols? service, CancellationTokenSource sequence, float height, float duration, int pulseCount, bool syncScaleIndex)
        {
            CancellationToken ct = sequence.Token;
            bool isFinished = false;
            try
            {
                float startHeight = viewModel.CurrentEyeHeight;
                if (duration > 0f)
                {
                    SendDirection(service, height.CompareTo(startHeight));
                }
                else
                {
                    pulseCount = 1;
                    SendDirection(service, 0);
                }
                Stopwatch stopwatch = Stopwatch.StartNew();
                for (int pulse = 1; pulse <= pulseCount; pulse++)
                {
                    bool isLast = pulse == pulseCount;
                    float pulseHeight = isLast ? height : startHeight + (height - startHeight) * pulse / pulseCount;
                    float time = isLast ? duration : duration * (1f - PulseRestRatio);
                    if (!await ScaleAndWaitAsync(pulseHeight, () => controller.StartScaling(false, false, pulseHeight, time, -1f), ct))
                    {
                        return;
                    }
                    if (!isLast)
                    {
                        double rest = pulse * duration - stopwatch.Elapsed.TotalSeconds;
                        if (rest > 0)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(rest), ct);
                        }
                        if (viewModel.IsScalingRunning || viewModel.CurrentTargetEyeHeight != pulseHeight)
                        {
                            return; // Something else started to scale during the rest.
                        }
                    }
                }
                isFinished = true;
            }
            catch (OperationCanceledException) { }
            finally
            {
                EndSequence(service, sequence, isFinished && syncScaleIndex ? height : null);
            }
        }

        /// <summary>Scales at a fixed rate up to the limit, until the contact is released.</summary>
        private async Task RunConstantAsync(Service_VRCOSCProtocols? service, CancellationTokenSource sequence, float rate)
        {
            float height = rate > 1f ? viewModel.MaxEyeHeight : viewModel.MinEyeHeight;
            bool isFinished = false;
            try
            {
                SendDirection(service, rate > 1f ? 1 : -1);
                isFinished = await ScaleAndWaitAsync(height, () => controller.StartScaling(false, true, height, -1f, rate), sequence.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                EndSequence(service, sequence, isFinished ? height : null);
            }
        }

        /// <summary>Returns false when the scaling was stopped, aborted or replaced by another one.</summary>
        private async Task<bool> ScaleAndWaitAsync(float height, Action startScaling, CancellationToken ct)
        {
            // The controller ignores a start that follows the previous one too closely.
            for (int i = 0; i < 5; i++)
            {
                ct.ThrowIfCancellationRequested();
                startScaling();
                if (viewModel.CurrentTargetEyeHeight == height)
                {
                    break;
                }
                await Task.Delay(30, ct);
            }
            while (viewModel.IsScalingRunning && viewModel.CurrentTargetEyeHeight == height)
            {
                await Task.Delay(20, ct);
            }
            return viewModel.CurrentTargetEyeHeight == height && viewModel.ScalingPercentage == 100;
        }

        /// <summary>Tells the avatar that the sequence has ended. With a final height the size menu is updated too.</summary>
        private void EndSequence(Service_VRCOSCProtocols? service, CancellationTokenSource sequence, float? finalHeight)
        {
            if (Interlocked.CompareExchange(ref _sequence, null, sequence) != sequence)
            {
                return; // Replaced or cancelled, the avatar already got the new state.
            }
            _isExternalRunning = false;
            SendDirection(service, 0);
            if (finalHeight.HasValue)
            {
                SendClosestScaleIndex(service, finalHeight.Value);
            }
        }

        /// <summary>Limits the height to the range set in the window.</summary>
        private float ClampHeight(float height)
        {
            return Math.Clamp(height, viewModel.MinEyeHeight, viewModel.MaxEyeHeight);
        }
        #endregion

        #region Send to avatar
        /// <summary>Tells the avatar whether it is growing, shrinking or neither. Only a change is sent.</summary>
        private void SendDirection(Service_VRCOSCProtocols? service, int direction)
        {
            direction = Math.Sign(direction);
            int previous = Interlocked.Exchange(ref _direction, direction);
            if (previous == direction)
            {
                return;
            }
            if (previous != 0)
            {
                service?.SendOscMessage(OSCData.GetFalseOSCData(previous > 0 ? IsGrowingPath : IsShrinkingPath, "F"));
            }
            if (direction != 0)
            {
                service?.SendOscMessage(OSCData.GetTrueOSCData(direction > 0 ? IsGrowingPath : IsShrinkingPath, "T"));
            }
        }

        /// <summary>Lets the size menu show the entry that is closest to the new height.</summary>
        private void SendClosestScaleIndex(Service_VRCOSCProtocols? service, float height)
        {
            int closest = 1;
            for (int i = 2; i < _scaleHeights.Length; i++)
            {
                if (MathF.Abs(_scaleHeights[i] - height) < MathF.Abs(_scaleHeights[closest] - height))
                {
                    closest = i;
                }
            }
            _lastSentScaleIndex = closest;
            service?.SendOscMessage(new OSCData(ScalePath, "i", closest));
        }
        #endregion

        #region Parse
        /// <summary>Reads a number with a period, whatever the system uses.</summary>
        private static bool TryParseFloat(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
        }

        /// <summary>Reads the value, the duration index and the pulses of an external command. Returns false when one is invalid.</summary>
        private static bool TryParseExternal(string[] parts, out float value, out int durationIndex, out int pulseCount)
        {
            durationIndex = 0;
            pulseCount = 0;
            return TryParseFloat(parts.ElementAtOrDefault(1) ?? "", out value) && value > 0f
                && int.TryParse(parts.ElementAtOrDefault(2), out durationIndex) && durationIndex >= 0 && durationIndex < _durations.Length
                && int.TryParse(parts.ElementAtOrDefault(3), out pulseCount) && pulseCount >= 1 && pulseCount <= MaxPulseCount;
        }

        /// <summary>The favorites are set in the JackalOSC application (setfav command) and read from its settings file.</summary>
        private static bool TryGetFavorite(int slot, out float height)
        {
            height = 0f;
            if (slot <= 0)
            {
                return false; // 0 is sent when the menu button is released.
            }
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackalScalingOSC", "settings.json");
                if (!File.Exists(path))
                {
                    return false;
                }
                using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));
                if (settings.RootElement.TryGetProperty("Favorites", out JsonElement favorites) && slot <= favorites.GetArrayLength())
                {
                    height = favorites[slot - 1].GetSingle();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
            {
                Debug.WriteLine($"Favorites: {ex.Message}");
            }
            return height > 0f;
        }
        #endregion
    }
}
