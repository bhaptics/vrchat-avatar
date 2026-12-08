using System;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace bHaptics.VRChatAvatar
{
    /// The build target's platform, the tool that does the build's work, and which of a device's receiver sets uploads.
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

        internal const string Ndmf = "NDMF";
        internal const string VRCFury = "VRCFury";

        /// Set by the VRCFury assembly on load: returns true when VRCFury builds the avatar at upload, so the callback
        /// before it can hand it the indicators.
        internal static Func<Transform, bool> VRCFuryBuilds;

        /// Returns the tool with which the upload selects setup's receiver sets and adds its indicators, NDMF or
        /// VRCFury; null when Switch Receivers and Apply do. VRCFury only adds, so it takes slots holding none of ours.
        internal static string GetBuildTool(HapticsSetup setup, IndicatorPlan plan)
        {
            if (SelectsSetsInBuild())
            {
                return Ndmf;
            }

            if (VRCFuryBuilds == null || !plan.StartsClean || setup.GetComponent<VRCAvatarDescriptor>() == null)
            {
                return null;
            }

            if (!VRCFuryBuilds(setup.transform))
            {
                return null;
            }

            return VRCFury;
        }

        /// Returns true when the build target is Android or iOS, where VRChat limits the contacts that aren't Local Only.
        public static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target is BuildTarget.Android or BuildTarget.iOS;
        }

        /// Make the PC set (v2) the one that uploads, on every platform, and keep
        /// the Quest set (v2m) inactive and EditorOnly so it never does.
        internal static void SelectUploadedSet(HapticDevice device)
        {
            SetUploaded(device.pc, true);
            SetUploaded(device.quest, false);
            device.pcParts.ForEach(part => SetUploaded(part, true));
            device.questParts.ForEach(part => SetUploaded(part, false));
        }

        /// SelectUploadedSet for every device of setup, recorded nowhere, for a build's copy of the avatar.
        /// Another avatar's objects are left out: a copy's references to them still point at the originals.
        internal static void SelectUploadedSets(HapticsSetup setup)
        {
            foreach (var device in setup.devices)
            {
                if (setup.IsOnThisAvatar(device))
                {
                    SelectUploadedSet(device);
                }
            }
        }

        /// Returns true when device's existing PC set and parts upload and its Quest ones don't.
        public static bool UploadsPcSet(HapticDevice device)
        {
            return Matches(device.pc, true) && Matches(device.quest, false)
                && device.pcParts.TrueForAll(part => Matches(part, true))
                && device.questParts.TrueForAll(part => Matches(part, false));
        }

        /// Returns true when some device of setup uploads its Quest set, as one set up for Quest before v2 served
        /// every platform does; Switch Receivers fixes it. Another avatar's objects are left out.
        public static bool HasMismatch(HapticsSetup setup)
        {
            return setup.devices.Exists(device => setup.IsOnThisAvatar(device) && !UploadsPcSet(device));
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
