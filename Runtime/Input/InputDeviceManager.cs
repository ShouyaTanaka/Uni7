using UnityEngine.InputSystem;

namespace Uni7.Input
{
    /// <summary>Tracks the device that actually triggered a configured action (not background polling timestamps).</summary>
    public static class InputDeviceManager
    {
        public static string GetDeviceName(InputAction.CallbackContext context)
        {
            return context.control != null && context.control.device != null
                ? context.control.device.displayName
                : "Unknown";
        }
    }
}
