using VRCScalerOSC.Service;

namespace VRCScalerOSC.Model.SupportAvatarTool
{
    /// <summary>
    /// Support for the parameters of one avatar tool. To support another tool, derive a class and add it to the list
    /// in the constructor of <see cref="Controller.Controller_Scaler"/>.
    /// </summary>
    public abstract class SupportAvatarTool()
    {
        /// <summary>The default height of the avatar in meters.</summary>
        public float DefaultEyeHeight = 1;
        /// <summary>The default height divided by the current height, as sent by VRChat.</summary>
        public float ScaleFactorInverse = 1;
        /// <summary>The current height of the avatar in meters, as sent by VRChat.</summary>
        public float EyeHeightAsMeters = 1;
        /// <summary>Registers the handlers of the addresses that are known in advance.</summary>
        public abstract void InitOSCFunctions(OscEventCollection functions);
        /// <summary>Called when the avatar changes and when OSC stops. Release here what the tool may still hold in VRChat.</summary>
        public virtual void ResetOSCControlValues(Service_VRCOSCProtocols? service) { }
        /// <summary>
        /// Called for an address without a handler, for example one that contains a number or a prefix.
        /// Returns the handler for it, or null when it does not belong to this tool.
        /// </summary>
        public abstract Action<bool, Service_VRCOSCProtocols?, OSCData>? TryAddNewFunction(OSCData initialData);
    }
}
