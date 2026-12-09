using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Dynamics.Contact.Components;

namespace bHaptics.VRChatAvatar
{
    /// What the legacy bHaptics package (1.x–2.x) left on an avatar
    /// or in the project. The inspector warns; nothing here deletes.
    public static class LegacyLeftovers
    {
        // Assets/bHapticsOSC, the same in every legacy version.
        private const string FolderGuid = "9b3e57fee7640ff468876b1eff944969";
        private static readonly string[] AddressPrefixes = Contract.LegacyPrefixes.Prepend(Contract.Prefix).ToArray();

        /// Get the uploaded receivers on setup's avatar that write a bHaptics address
        /// outside its devices' objects. A node the user moved out of its set is
        /// among them: nothing references it, so it can't be told from a leftover.
        public static List<VRCContactReceiver> FindForeignReceivers(HapticsSetup setup)
        {
            // A device owns what is under its root, and its sets and parts wherever they are.
            var owned = new List<Transform>();
            foreach (var device in setup.devices.Where(setup.IsOnThisAvatar))
            {
                owned.AddRange(DeviceBuilder.GetSetsAndParts(device).Select(o => o.transform));
                if (device.deviceRoot != null)
                {
                    owned.Add(device.deviceRoot);
                }
            }

            return setup.GetComponentsInChildren<VRCContactReceiver>(true)
                .Where(r => r.parameter != null && AddressPrefixes.Any(r.parameter.StartsWith))
                .Where(r => UploadChecks.IsUploaded(r, setup.transform) && !owned.Any(r.transform.IsChildOf))
                .ToList();
        }

        /// Returns the legacy package's folder, wherever it was moved, or null when it's gone.
        public static string FindFolder()
        {
            var path = AssetDatabase.GUIDToAssetPath(FolderGuid);
            return AssetDatabase.IsValidFolder(path) ? path : null;
        }
    }
}
