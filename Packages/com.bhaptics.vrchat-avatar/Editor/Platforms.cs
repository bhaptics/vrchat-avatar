using System;
using UnityEditor;
using UnityEngine;

namespace bHaptics.VRChatAvatar
{
    /// The build target's platform, and which of a device's receiver sets uploads for it.
    public static class Platforms
    {
        /// Set by the NDMF assembly on load: returns true when NDMF runs at upload, and with it the pass that selects the sets.
        internal static Func<bool> BuildSelectsSets;

        /// Raised by the NDMF assembly when NDMF's settings change, so the inspector shows what the build will do.
        internal static event Action BuildSelectsSetsChanged;

        internal static void NotifyBuildSelectsSetsChanged()
        {
            BuildSelectsSetsChanged?.Invoke();
        }

        /// Returns true when the build itself makes every device upload the build target's set, so a mismatch doesn't block it.
        internal static bool SelectsSetsInBuild()
        {
            return BuildSelectsSets != null && BuildSelectsSets();
        }

        /// Returns true when the build target is Android or iOS, which upload the Quest set (v2m).
        public static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target is BuildTarget.Android or BuildTarget.iOS;
        }

        /// Make the platform's set the one that uploads, and keep
        /// the other one inactive and EditorOnly so it never does.
        internal static void SelectUploadedSet(HapticDevice device, bool isMobile)
        {
            SetUploaded(device.pc, !isMobile);
            SetUploaded(device.quest, isMobile);
            device.pcParts.ForEach(part => SetUploaded(part, !isMobile));
            device.questParts.ForEach(part => SetUploaded(part, isMobile));
        }

        /// SelectUploadedSet for every device of setup, recorded nowhere, for a build's copy of the avatar.
        /// Another avatar's objects are left out: a copy's references to them still point at the originals.
        internal static void SelectUploadedSets(HapticsSetup setup, bool isMobile)
        {
            foreach (var device in setup.devices)
            {
                if (setup.IsOnThisAvatar(device))
                {
                    SelectUploadedSet(device, isMobile);
                }
            }
        }

        /// Returns true when every existing set and part of device uploads only on its own platform.
        public static bool MatchesPlatform(HapticDevice device, bool isMobile)
        {
            return Matches(device.pc, !isMobile) && Matches(device.quest, isMobile)
                && device.pcParts.TrueForAll(part => Matches(part, !isMobile))
                && device.questParts.TrueForAll(part => Matches(part, isMobile));
        }

        /// Returns true when some device of setup uploads the other platform's set; Switch Receivers fixes it.
        /// Another avatar's objects are left out.
        public static bool HasMismatch(HapticsSetup setup, bool isMobile)
        {
            return setup.devices.Exists(device => setup.IsOnThisAvatar(device) && !MatchesPlatform(device, isMobile));
        }

        /// Activate target and clear its tag, or deactivate it and tag it EditorOnly so it never uploads.
        internal static void SetUploaded(GameObject target, bool uploaded)
        {
            // An object the user deleted stays missing; Reset builds it again.
            if (target == null)
            {
                return;
            }

            target.SetActive(uploaded);
            target.tag = uploaded ? "Untagged" : "EditorOnly";
        }

        /// Returns true when set is missing, or uploads exactly when it should.
        private static bool Matches(GameObject set, bool shouldUpload)
        {
            if (set == null)
            {
                return true;
            }

            return IsUploaded(set) == shouldUpload;
        }

        /// The set's own state only; UploadChecks.IsUploaded also looks at its parents.
        private static bool IsUploaded(GameObject set)
        {
            return set.activeSelf && !set.CompareTag("EditorOnly");
        }
    }
}
