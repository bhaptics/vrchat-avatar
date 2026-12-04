using System.Collections.Generic;
using System.Linq;
using bHaptics.VRChatAvatar;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using nadena.dev.ndmf.config;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

[assembly: ExportsPlugin(typeof(NdmfPlugin))]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("com.bhaptics.vrchat-avatar.Tests.Ndmf")]

namespace bHaptics.VRChatAvatar
{
    /// Does to the avatar being built what Switch Receivers and Apply Indicators do. This assembly compiles only with
    /// NDMF installed. UploadCheckCallback still checks the avatar NDMF hands over.
    internal class NdmfPlugin : Plugin<NdmfPlugin>
    {
        public override string QualifiedName => "com.bhaptics.vrchat-avatar";
        public override string DisplayName => "bHaptics Avatar";

        [InitializeOnLoadMethod]
        private static void Register()
        {
            Platforms.BuildSelectsSets = () => RunsPasses(EditorApplication.isPlayingOrWillChangePlaymode);
            Config.OnChange += Platforms.NotifyBuildSelectsSetsChanged;
            IndicatorPlanner.OtherToolsParameters = GetOtherToolsParameters;
        }

        /// Get whether NDMF runs its passes, by the user's NDMF settings: Apply on Play in Play Mode, Apply on Build
        /// at upload. NDMF's own hook decides the same way.
        internal static bool RunsPasses(bool isPlayMode)
        {
            if (isPlayMode)
            {
                return Config.ApplyOnPlay;
            }

            return Config.ApplyOnBuild;
        }

        /// Get the synced parameters NDMF plugins such as Modular Avatar report for the avatar, which they add in the
        /// upload. The planner counts the avatar's own Expression Parameters itself.
        private static IEnumerable<(string name, int bits)> GetOtherToolsParameters(Transform avatarRoot)
        {
            // With NDMF off for this build, no plugin runs.
            if (!RunsPasses(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                return Enumerable.Empty<(string, int)>();
            }

            return ParameterInfo.ForUI.GetParametersForObject(avatarRoot.gameObject)
                .Where(p => p.BitUsage > 0 && !(p.Source is VRCAvatarDescriptor))
                .Select(p => (p.EffectiveName, p.BitUsage));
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
            }).Then.Run("Plan indicators", IndicatorBuildPass.Plan);

            // Before Modular Avatar merges its animators in Transforming, so an MA FX in Replace mode drops our layers.
            // VRCFury merges after NDMF's phases.
            InPhase(BuildPhase.Generating).WithRequiredExtension(typeof(AnimatorServicesContext),
                seq => seq.Run("Write indicators", IndicatorBuildPass.Write));
        }
    }
}
