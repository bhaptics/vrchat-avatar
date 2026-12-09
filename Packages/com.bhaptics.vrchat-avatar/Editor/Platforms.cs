using System;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace bHaptics.VRChatAvatar
{
    /// The build target's platform and the tool that does the build's work.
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
    }
}
