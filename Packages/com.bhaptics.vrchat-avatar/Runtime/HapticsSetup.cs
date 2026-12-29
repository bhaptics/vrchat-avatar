using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;

namespace bHaptics.VRChatAvatar
{
    [DisallowMultipleComponent]
    [AddComponentMenu("bHaptics/bHaptics Setup")]
    [HelpURL("https://www.bhaptics.com/games/experiences/vr-chat/guide/avatar-package-v3/")]
    public class HapticsSetup : MonoBehaviour, IEditorOnly
    {
        public List<HapticDevice> devices = new();

        public HapticDevice FindDevice(DeviceDefinition definition)
        {
            return devices.Find(d => d.definition == definition);
        }

        public bool IsOnThisAvatar(HapticDevice device)
        {
            return device.deviceRoot == null || device.deviceRoot.IsChildOf(transform);
        }
    }
}
