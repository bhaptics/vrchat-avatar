using System.Linq;
using com.vrcfury.api;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase.Editor.BuildPipeline;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("com.bhaptics.vrchat-avatar.Tests.VRCFury")]

namespace bHaptics.VRChatAvatar
{
    /// Does to the avatar being built what Switch Receivers and Apply Indicators do, on an avatar VRCFury builds: it
    /// selects the receiver sets, and hands the indicators to VRCFury as a Full Controller to merge. Saves nothing.
    /// This assembly compiles only with VRCFury installed.
    internal class VRCFuryBuildCallback : IVRCSDKPreprocessAvatarCallback
    {
        // Found by name, since VRCFury's components are internal; a renamed type just goes unseen.
        private const string ComponentType = "VF.Component.VRCFuryComponent, VRCFury";
        private const string DebugInfoType = "VRCFuryDebugInfo"; // not a feature: VRCFury doesn't build for it

        // Before VRCFury (-10000), which removes EditorOnly objects and then merges the components it finds.
        public int callbackOrder => -20000;

        [InitializeOnLoadMethod]
        private static void Register()
        {
            Platforms.VRCFuryBuilds = Builds;
        }

        /// Returns true when avatarRoot carries a VRCFury component that uploads, so VRCFury builds the avatar.
        private static bool Builds(Transform avatarRoot)
        {
            var type = System.Type.GetType(ComponentType);
            if (type == null)
            {
                return false;
            }

            return avatarRoot.GetComponentsInChildren(type, true)
                .Any(component => component.GetType().Name != DebugInfoType && !UploadChecks.IsEditorOnly(component, avatarRoot));
        }

        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            // Only the root's setup owns the avatar's FX and parameters.
            var setup = avatarGameObject.GetComponent<HapticsSetup>();
            if (setup == null)
            {
                return true;
            }

            var isMobile = Platforms.IsBuildTargetMobile();
            var plan = IndicatorPlanner.Plan(setup, isMobile);
            if (Platforms.GetBuildTool(setup, plan) != Platforms.VRCFury)
            {
                return true;
            }

            Platforms.SelectUploadedSets(setup, isMobile);
            if (plan.layers.Count > 0 && IndicatorApplier.LayerWriter == null)
            {
                plan.blockers.Add(IndicatorApplier.AacMissing);
            }

            if (plan.blockers.Count > 0)
            {
                IndicatorApplier.LeaveOutIndicators(setup, string.Join(" ", plan.blockers));
                // The Bools still go in as a Quest build declares them, so they keep their positions.
                plan = IndicatorPlanner.PlanBoolsOnly(setup, isMobile);
            }

            if (plan.blockers.Count > 0 || plan.bools.Count == 0)
            {
                return true;
            }

            var controller = FuryComponents.CreateFullController(avatarGameObject);
            // Global parameters keep their names; the Players read only the contract addresses.
            controller.AddGlobalParam(IndicatorPlanner.ReceiverPrefix + "*");
            controller.AddGlobalParam(IndicatorPlanner.Prefix + "*");
            controller.AddParams(CreateParameters(plan));
            if (plan.layers.Count > 0)
            {
                controller.AddController(WriteLayers(plan, setup.transform));
            }

            return true;
        }

        /// Create the indicators' synced Bools in memory; VRCFury adds them to the avatar's parameters.
        private static VRCExpressionParameters CreateParameters(IndicatorPlan plan)
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.name = "bHaptics Indicators";
            parameters.parameters = plan.bools.Select(name => new VRCExpressionParameters.Parameter
            {
                name = name,
                valueType = VRCExpressionParameters.ValueType.Bool,
                networkSynced = true,
                saved = false, // the SDK's default is true
            }).ToArray();
            return parameters;
        }

        /// Write the layers with AAC into a controller in memory, with the FX's Write Defaults; VRCFury copies what it
        /// merges.
        private static AnimatorController WriteLayers(IndicatorPlan plan, Transform avatarRoot)
        {
            var written = new AnimatorController { name = "bHaptics Indicators" };
            var writeDefaults = false;
            if (plan.fx != null)
            {
                // The writer follows the type the FX declares IsLocal with. The setter, unlike AddParameter, records no Undo.
                written.parameters = plan.fx.parameters.Where(p => p.name == IndicatorPlanner.IsLocal)
                    .Select(p => new AnimatorControllerParameter { name = p.name, type = p.type }).ToArray();
                writeDefaults = IndicatorApplier.GetWriteDefaults(plan.fx);
            }

            IndicatorApplier.LayerWriter(written, plan.layers, avatarRoot, writeDefaults);
            return written;
        }
    }
}
