using System;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace bHaptics.VRChatAvatar
{
    /// The build target's platform, the tool that does the build's work, and what an earlier version's Quest sets left.
    public static class Platforms
    {
        /// Set by the NDMF assembly on load: returns true when NDMF runs at upload, and with it the passes that add the indicators.
        internal static Func<bool> NdmfBuilds;

        /// Raised by the NDMF assembly when NDMF's settings change, so the inspector shows what the build will do.
        internal static event Action NdmfBuildsChanged;

        internal static void NotifyNdmfBuildsChanged()
        {
            NdmfBuildsChanged?.Invoke();
        }

        internal const string EditorOnly = "EditorOnly"; // Unity's tag for objects that builds leave out

        internal const string Ndmf = "NDMF";
        internal const string VRCFury = "VRCFury";

        /// Set by the VRCFury assembly on load: returns true when VRCFury builds the avatar at upload, so the callback
        /// before it can hand it the indicators.
        internal static Func<Transform, bool> VRCFuryBuilds;

        /// Returns the tool with which the upload adds setup's indicators, NDMF or VRCFury; null when Apply does.
        /// VRCFury only adds, so it takes slots holding none of ours.
        internal static string GetBuildTool(HapticsSetup setup, IndicatorPlan plan)
        {
            if (NdmfBuilds != null && NdmfBuilds())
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

        /// Returns true when device still has the Quest set, parts or mesh an earlier version made, or its receiver set
        /// or parts are still off as that version left them for Quest. Remove Quest Receivers fixes it.
        public static bool HasQuestLeftovers(HapticDevice device)
        {
            return device.quest != null || device.questMeshObject != null
                || device.questParts.Exists(part => part != null)
                || (device.receiverSet != null && !IsUploaded(device.receiverSet))
                || device.parts.Exists(part => part != null && !IsUploaded(part));
        }

        /// Returns true when some device of setup has Quest leftovers. Another avatar's objects are left out.
        public static bool HasQuestLeftovers(HapticsSetup setup)
        {
            return setup.devices.Exists(device => setup.IsOnThisAvatar(device) && HasQuestLeftovers(device));
        }

        /// Returns true when some device of setup has its Quest set or a Quest part on, which blocks the upload.
        public static bool UploadsQuestSet(HapticsSetup setup)
        {
            return setup.devices.Exists(device => setup.IsOnThisAvatar(device)
                && ((device.quest != null && IsUploaded(device.quest)) || device.questParts.Exists(part => part != null && IsUploaded(part))));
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
            target.tag = uploaded ? "Untagged" : EditorOnly;
        }

        /// The set's own state only; UploadChecks.IsUploaded also looks at its parents.
        private static bool IsUploaded(GameObject set)
        {
            return set.activeSelf && !set.CompareTag(EditorOnly);
        }
    }
}
