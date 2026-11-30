using bHaptics.VRChatAvatar;
using nadena.dev.ndmf;
using nadena.dev.ndmf.config;
using UnityEditor;

[assembly: ExportsPlugin(typeof(NdmfPlugin))]

namespace bHaptics.VRChatAvatar
{
    /// Does to the avatar being built what Switch Receivers does in the scene. This assembly compiles only with
    /// NDMF installed; NDMF's errors don't stop a build, so UploadCheckCallback still blocks.
    internal class NdmfPlugin : Plugin<NdmfPlugin>
    {
        public override string QualifiedName => "com.bhaptics.vrchat-avatar";
        public override string DisplayName => "bHaptics Avatar";

        [InitializeOnLoadMethod]
        private static void Register()
        {
            // Apply on Build is the user's NDMF setting; with it off, no pass runs at upload.
            Platforms.BuildSelectsSets = () => Config.ApplyOnBuild;
        }

        protected override void Configure()
        {
            // Before Resolving removes EditorOnly objects, so the other platform's set goes with them.
            InPhase(BuildPhase.FirstChance).Run("Select receiver sets", context =>
            {
                var isMobile = Platforms.IsBuildTargetMobile();
                foreach (var setup in context.AvatarRootObject.GetComponentsInChildren<HapticsSetup>(true))
                {
                    Platforms.SelectUploadedSets(setup, isMobile);
                }
            });
        }
    }
}
