using VRCScalerOSC.Service;
using VRCScalerOSC.ViewModel;

namespace VRCScalerOSC.Model.SupportAvatarTool
{
    /// <summary>
    /// Lets an avatar menu control the camera of VRChat. The values of the menu (oscPathPrefix) are converted and sent to /usercamera,
    /// and the switches of the camera are sent back to the menu while the avatar loads.
    /// </summary>
    public class MenuControlCamera(string oscPathPrefix, ViewModel_MCC viewModel) : SupportAvatarTool
    {
        private Timer _timer1 = new((state) => { }, null, Timeout.Infinite, Timeout.Infinite);
        private Timer _timer2 = new((state) => { }, null, Timeout.Infinite, Timeout.Infinite);
        private bool _timer1Runing = false;
        private bool _timer2Runing = false;
        private float _lookAtMeXOffsetPuppet = 0f;
        private float _lookAtMeYOffsetPuppet = 0f;

        /// <summary>Registers the parameters of the camera (/usercamera) and those of the menu (oscPathPrefix).</summary>
        public override void InitOSCFunctions(OscEventCollection functions)
        {
            functions.AddEvent("/usercamera/Mode", (_, service, data) =>
            {
                if (data.ValueI.HasValue)
                {
                    viewModel.Mode = data.ValueI.Value;
                    if (viewModel.Mode != 0)
                    {
                        // The values were ignored while the camera was closed.
                        service?.IgnoreAddrListRemoveByKeyWord("/usercamera/");
                    }
                }
            });
            functions.AddEvent("/usercamera/Close", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Capture", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/CaptureDelayed", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/TriggerTakesPhotos", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/DollyPathsStayVisible", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/RollWhileFlying", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/GreenScreen", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Lock", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/OrientationIsLandscape", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Flying", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/SmoothMovement", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/AutoLevelRoll", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/AutoLevelPitch", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/ShowUIInCamera", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/LocalPlayer", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/RemotePlayer", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Environment", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Streaming", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/ShowFocus", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/AudioFromCamera", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/LookAtMe", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Zoom", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Exposure", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/FocalDistance", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Aperture", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Hue", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Saturation", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Lightness", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/FlySpeed", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/TurnSpeed", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/SmoothingStrength", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/PhotoRate", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/Duration", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/LookAtMeXOffset", SetOSCDataToMenuControlCameraViewModel);
            functions.AddEvent("/usercamera/LookAtMeYOffset", SetOSCDataToMenuControlCameraViewModel);

            functions.AddEvent($"{oscPathPrefix}/Mode", (IsInitialized, service, data) =>
            {
                if (IsInitialized && data.ValueI.HasValue)
                {
                    if (data.ValueI.Value > 0)
                    {
                        service?.SendOscMessage(new OSCData("/usercamera/Mode", "i", data.ValueI.Value));
                    }
                }
            });
            functions.AddEvent($"{oscPathPrefix}/Close", TransferButtonData);
            functions.AddEvent($"{oscPathPrefix}/Capture", TransferButtonData);
            functions.AddEvent($"{oscPathPrefix}/CaptureDelayed", TransferButtonData);
            functions.AddEvent($"{oscPathPrefix}/TriggerTakesPhotos", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/DollyPathsStayVisible", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/RollWhileFlying", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/GreenScreen", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/Lock", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/OrientationIsLandscape", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/Flying", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/SmoothMovement", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/AutoLevelRoll", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/AutoLevelPitch", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/ShowUIInCamera", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/LocalPlayer", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/RemotePlayer", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/Environment", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/Streaming", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/ShowFocus", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/AudioFromCamera", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/LookAtMe", TransferToggleData);
            functions.AddEvent($"{oscPathPrefix}/Zoom", TransferValueDataZoom);
            functions.AddEvent($"{oscPathPrefix}/Exposure", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/FocalDistance", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/Aperture", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/Hue", TransferValueDataHSV);
            functions.AddEvent($"{oscPathPrefix}/Saturation", TransferValueDataHSV);
            functions.AddEvent($"{oscPathPrefix}/Lightness", TransferValueDataHSV);
            functions.AddEvent($"{oscPathPrefix}/FlySpeed", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/TurnSpeed", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/SmoothingStrength", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/PhotoRate", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/Duration", TransferValueDataCamera);
            functions.AddEvent($"{oscPathPrefix}/LookAtMeOffsetPuppetOn", (IsInitialized, service, data) =>
            {
                if (data.ValueB.HasValue && !data.ValueB.Value)
                {
                    _timer1.Change(Timeout.Infinite, Timeout.Infinite);
                    _timer1Runing = false;
                    _timer2.Change(Timeout.Infinite, Timeout.Infinite);
                    _timer2Runing = false;
                }
            });
            functions.AddEvent($"{oscPathPrefix}/LookAtMeXOffset", (IsInitialized, service, data) =>
            {
                if (data.ValueF.HasValue)
                {
                    _lookAtMeXOffsetPuppet = data.ValueF.Value;
                    if (_lookAtMeXOffsetPuppet > 0.3 || _lookAtMeXOffsetPuppet < -0.3)
                    {
                        if (!_timer1Runing)
                        {

                            _timer1Runing = true;
                            _timer1.Change(Timeout.Infinite, Timeout.Infinite);
                            // The puppet sends its position only when it moves, so keep going while it is held.
                            _timer1 = new Timer((seate) =>
                            {
                                service?.SendOscMessage(new OSCData("/usercamera/LookAtMeXOffset", "f", LCO(viewModel.LookAtMeXOffset - _lookAtMeXOffsetPuppet * -0.5f, "LookAtMeXOffset")));
                            }, null, 0, 50);
                        }
                    }
                    else
                    {
                        _timer1.Change(Timeout.Infinite, Timeout.Infinite);
                        _timer1Runing = false;
                    }
                }
            });
            functions.AddEvent($"{oscPathPrefix}/LookAtMeYOffset", (IsInitialized, service, data) =>
            {
                if (data.ValueF.HasValue)
                {
                    _lookAtMeYOffsetPuppet = data.ValueF.Value;
                    if (_lookAtMeYOffsetPuppet > 0.3 || _lookAtMeYOffsetPuppet < -0.3)
                    {
                        if (!_timer2Runing)
                        {
                            _timer2Runing = true;
                            _timer2.Change(Timeout.Infinite, Timeout.Infinite);
                            _timer2 = new Timer((seate) =>
                            {
                                service?.SendOscMessage(new OSCData("/usercamera/LookAtMeYOffset", "f", LCO(viewModel.LookAtMeYOffset - _lookAtMeYOffsetPuppet * 0.5f, "LookAtMeYOffset")));
                            }, null, 0, 50);
                        }
                    }
                    else
                    {
                        _timer2.Change(Timeout.Infinite, Timeout.Infinite);
                        _timer2Runing = false;
                    }
                }
            });
        }
        /// <summary>Keeps the values of the camera. While it is closed (Mode 0) they are ignored, and the buttons always are.</summary>
        private void SetOSCDataToMenuControlCameraViewModel(bool isInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if ((isInitialized && viewModel.Mode == 0))
            {
                service?.IgnoreAddrListAdd(data);
            }
            else if (!SetOSCDataToViewModel(data))
            {
                service?.IgnoreAddrListAdd(data);
            }
            else if (!isInitialized && data.IsBool && data.ValueB.HasValue)
            {
                if (data.ValueB.Value)
                {
                    service?.SendOscMessage(OSCData.GetTrueOSCData($"{oscPathPrefix}{data.Addr["/usercamera".Length..]}", "T"));
                }
                else
                {
                    service?.SendOscMessage(OSCData.GetFalseOSCData($"{oscPathPrefix}{data.Addr["/usercamera".Length..]}", "F"));
                }
            }
        }
        /// <summary>A button is pressed and released at once.</summary>
        private void TransferButtonData(bool IsInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if (IsInitialized)
            {
                if (data.ValueB.HasValue && data.ValueB.Value)
                {
                    service?.SendOscMessage(OSCData.GetTrueOSCData("/usercamera" + data.Addr[oscPathPrefix.Length..].ToString(), "T"));
                    service?.SendOscMessage(OSCData.GetFalseOSCData("/usercamera" + data.Addr[oscPathPrefix.Length..].ToString(), data.TypeString));
                }
            }
        }
        /// <summary>Passes a switch of the menu on to the camera.</summary>
        private void TransferToggleData(bool IsInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if (IsInitialized)
            {
                if (data.ValueB.HasValue && data.ValueB.Value)
                {
                    service?.SendOscMessage(OSCData.GetTrueOSCData("/usercamera" + data.Addr[oscPathPrefix.Length..].ToString(), "T"));
                }
                else if (data.ValueB.HasValue && !data.ValueB.Value)
                {
                    service?.SendOscMessage(OSCData.GetFalseOSCData("/usercamera" + data.Addr[oscPathPrefix.Length..].ToString(), "F"));
                }
            }
        }
        /// <summary>0.5 in the menu is the default. Each half goes linearly to the minimum or the maximum.</summary>
        private void TransferValueDataCamera(bool IsInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if (IsInitialized && data.ValueF.HasValue)
            {
                string param = data.Addr[oscPathPrefix.Length..].ToString().Trim('/');
                float valueF = data.ValueF.Value;
                if (data.ValueF.Value > 0.5f)
                {
                    valueF = (valueF - 0.5f) * 2f * (ParamLimit[param][2] - ParamLimit[param][0]) + ParamLimit[param][0];
                }
                else if (data.ValueF.Value < 0.5f)
                {
                    valueF = valueF * 2f * (ParamLimit[param][0] - ParamLimit[param][1]) + ParamLimit[param][1];
                }
                else
                {
                    valueF = ParamLimit[param][0];
                }
                service?.SendOscMessage(new OSCData("/usercamera/" + param, "f", LCO(valueF, param)));
            }
        }
        /// <summary>0 to 1 in the menu goes linearly from the minimum to the maximum.</summary>
        private void TransferValueDataHSV(bool IsInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if (IsInitialized && data.ValueF.HasValue)
            {
                string param = data.Addr[oscPathPrefix.Length..].ToString().Trim('/');
                float valueF = data.ValueF.Value;
                valueF = valueF * (ParamLimit[param][2] - ParamLimit[param][1]) + ParamLimit[param][1];
                service?.SendOscMessage(new OSCData("/usercamera/" + param, "f", LCO(valueF, param)));
            }
        }
        /// <summary>0.5 in the menu is the default. Each half is exponential, so that the same movement always zooms by the same factor.</summary>
        private void TransferValueDataZoom(bool IsInitialized, Service_VRCOSCProtocols? service, OSCData data)
        {
            if (IsInitialized && data.ValueF.HasValue)
            {
                string param = data.Addr[oscPathPrefix.Length..].ToString().Trim('/');
                float valueF = data.ValueF.Value;
                if (data.ValueF.Value > 0.5f)
                {
                    valueF = ParamLimit[param][0] * MathF.Pow(ParamLimit[param][2]/ ParamLimit[param][0], (valueF - 0.5f) * 2f);
                }
                else if (data.ValueF.Value < 0.5f)
                {
                    valueF = ParamLimit[param][1] * MathF.Pow(ParamLimit[param][0] / ParamLimit[param][1], valueF * 2f);
                }
                else
                {
                    valueF = ParamLimit[param][0];
                }
                service?.SendOscMessage(new OSCData("/usercamera/" + param, "f", LCO(valueF, param)));
            }
        }
        /// <summary>All addresses are known in advance, so there is nothing to add.</summary>
        public override Action<bool, Service_VRCOSCProtocols?, OSCData>? TryAddNewFunction(OSCData initialData)
        {
            return null;
        }
        /// <summary>Stores a value of the camera in the view model. Returns false for the buttons and for unknown addresses.</summary>
        public bool SetOSCDataToViewModel(OSCData data)
        {
            switch (data.Addr)
            {
                case "/usercamera/Mode":
                    if (data.ValueI.HasValue) viewModel.Mode = data.ValueI.Value;
                    return true;
                case "/usercamera/Close":
                case "/usercamera/Capture":
                case "/usercamera/CaptureDelayed":
                    return false;
                case "/usercamera/TriggerTakesPhotos":
                    viewModel.TriggerTakesPhotos = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/DollyPathsStayVisible":
                    viewModel.DollyPathsStayVisible = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/RollWhileFlying":
                    viewModel.RollWhileFlying = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/GreenScreen":
                    viewModel.GreenScreen = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/Lock":
                    viewModel.Lock = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/OrientationIsLandscape":
                    viewModel.OrientationIsLandscape = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/Flying":
                    viewModel.Flying = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/SmoothMovement":
                    viewModel.SmoothMovement = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/AutoLevelRoll":
                    viewModel.AutoLevelRoll = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/AutoLevelPitch":
                    viewModel.AutoLevelPitch = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/ShowUIInCamera":
                    viewModel.ShowUIInCamera = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/LocalPlayer":
                    viewModel.LocalPlayer = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/RemotePlayer":
                    viewModel.RemotePlayer = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/Environment":
                    viewModel.Environment = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/Streaming":
                    viewModel.Streaming = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/ShowFocus":
                    viewModel.ShowFocus = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/AudioFromCamera":
                    viewModel.AudioFromCamera = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/LookAtMe":
                    viewModel.LookAtMe = data.ValueB.HasValue && data.ValueB.Value; return true;
                case "/usercamera/Zoom":
                    if (data.ValueF.HasValue) viewModel.Zoom = data.ValueF.Value;
                    return true;
                case "/usercamera/Exposure":
                    if (data.ValueF.HasValue) viewModel.Exposure = data.ValueF.Value;
                    return true;
                case "/usercamera/FocalDistance":
                    if (data.ValueF.HasValue) viewModel.FocalDistance = data.ValueF.Value;
                    return true;
                case "/usercamera/Aperture":
                    if (data.ValueF.HasValue) viewModel.Aperture = data.ValueF.Value;
                    return true;
                case "/usercamera/Hue":
                    if (data.ValueF.HasValue) viewModel.Hue = data.ValueF.Value;
                    return true;
                case "/usercamera/Saturation":
                    if (data.ValueF.HasValue) viewModel.Saturation = data.ValueF.Value;
                    return true;
                case "/usercamera/Lightness":
                    if (data.ValueF.HasValue) viewModel.Lightness = data.ValueF.Value;
                    return true;
                case "/usercamera/FlySpeed":
                    if (data.ValueF.HasValue) viewModel.FlySpeed = data.ValueF.Value;
                    return true;
                case "/usercamera/TurnSpeed":
                    if (data.ValueF.HasValue) viewModel.TurnSpeed = data.ValueF.Value;
                    return true;
                case "/usercamera/SmoothingStrength":
                    if (data.ValueF.HasValue) viewModel.SmoothingStrength = data.ValueF.Value;
                    return true;
                case "/usercamera/PhotoRate":
                    if (data.ValueF.HasValue) viewModel.PhotoRate = data.ValueF.Value;
                    return true;
                case "/usercamera/Duration":
                    if (data.ValueF.HasValue) viewModel.Duration = data.ValueF.Value;
                    return true;
                case "/usercamera/LookAtMeXOffset":
                    if (data.ValueF.HasValue) viewModel.LookAtMeXOffset = data.ValueF.Value;
                    return true;
                case "/usercamera/LookAtMeYOffset":
                    if (data.ValueF.HasValue) viewModel.LookAtMeYOffset = data.ValueF.Value;
                    return true;
            }
            return false;
        }

        private readonly Dictionary<string, float[]> ParamLimit = new()
        {
            //Default, Minimum, Maximum
            {"Zoom",              new float[]{45f,20f,300f} },
            {"Exposure",          new float[]{0f,-10f,4f} },
            {"FocalDistance",     new float[]{1.5f,0f,10f} },
            {"Aperture",          new float[]{15f,1.4f,32f} },
            {"Hue",               new float[]{360f,0f,360f} },
            {"Saturation",        new float[]{100f,0f,100f} },
            {"Lightness",         new float[]{50f,0f,50f} },
            {"LookAtMeXOffset",   new float[]{0f,-25f,25f} },
            {"LookAtMeYOffset",   new float[]{0f,-25f,25f} },
            {"FlySpeed",          new float[]{3f,0.1f,15f} },
            {"TurnSpeed",         new float[]{1f,0.1f,5f} },
            {"SmoothingStrength", new float[]{5f,0.1f,10f} },
            {"PhotoRate",         new float[]{1f,0.1f,2f} },
            {"Duration",          new float[]{2f,0.1f,60f} },
        };

        /// <summary>Limits the value to the range of the parameter.</summary>
        private float LCO(float value, string param)
        {
            if (value <= ParamLimit[param][1])
            {
                return ParamLimit[param][1];
            }
            if (value >= ParamLimit[param][2])
            {
                return ParamLimit[param][2];
            }
            return value;
        }
    }
}
