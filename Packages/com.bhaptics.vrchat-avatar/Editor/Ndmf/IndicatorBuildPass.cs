using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace bHaptics.VRChatAvatar
{
    /// Does to the avatar being built what Apply Indicators does to the assets, saving nothing: the layers go into the
    /// FX NDMF holds for every plugin, the Bools into a copy of the Expression Parameters in memory.
    internal static class IndicatorBuildPass
    {
        /// What the build does for one setup, decided in FirstChance and carried out in Generating.
        private class Work
        {
            public IndicatorPlan plan; // null for a setup below the avatar root
            public IndicatorPlan fallback; // when something blocks the plan: the Bools without layers
        }

        private class Plans
        {
            public readonly Dictionary<HapticsSetup, Work> bySetup = new();
        }

        /// Plan while the avatar being built is still what the inspector sees. Once a plugin has committed NDMF's
        /// animators, as Modular Avatar does in Resolving, the FX slot holds a copy NDMF empties when it reopens them.
        internal static void Plan(BuildContext context)
        {
            var isMobile = Platforms.IsBuildTargetMobile();
            var plans = context.GetState<Plans>().bySetup;
            foreach (var setup in context.AvatarRootObject.GetComponentsInChildren<HapticsSetup>(true))
            {
                // Only the root's setup owns the avatar's FX and parameters, even when another sits on a descriptor.
                if (setup.gameObject != context.AvatarRootObject)
                {
                    plans[setup] = new Work();
                    continue;
                }

                var work = new Work { plan = IndicatorPlanner.Plan(setup, isMobile) };
                if (work.plan.layers.Count > 0 && IndicatorApplier.LayerWriter == null)
                {
                    work.plan.blockers.Add(IndicatorApplier.AacMissing);
                }

                if (work.plan.blockers.Count > 0)
                {
                    work.fallback = IndicatorPlanner.PlanBoolsOnly(setup, isMobile);
                }

                plans[setup] = work;
            }
        }

        internal static void Write(BuildContext context)
        {
            var animators = context.Extension<AnimatorServicesContext>();
            foreach (var entry in context.GetState<Plans>().bySetup)
            {
                // A setup under an EditorOnly object went with it in Resolving.
                if (entry.Key != null)
                {
                    Write(animators, entry.Key, entry.Value);
                }
            }
        }

        private static void Write(AnimatorServicesContext animators, HapticsSetup setup, Work work)
        {
            if (work.plan == null)
            {
                LeaveOutIndicators(setup, IndicatorPlanner.NotOnRoot);
                return;
            }

            var descriptor = setup.GetComponent<VRCAvatarDescriptor>();
            if (work.plan.blockers.Count == 0)
            {
                WriteFx(animators, work.plan, setup.transform);
                WriteParameters(descriptor, work.plan);
                return;
            }

            LeaveOutIndicators(setup, string.Join(" ", work.plan.blockers));
            // Ours still come out of the FX wherever Apply could edit it, so no other schema is left behind, and the Bools
            // go in as a Quest build declares them, so a PC build missing only its layers keeps their positions.
            if (descriptor != null && !work.fallback.fxUneditable)
            {
                WriteFx(animators, work.fallback, setup.transform);
            }

            if (work.fallback.blockers.Count == 0)
            {
                WriteParameters(descriptor, work.fallback);
            }
        }

        /// Write our layers into the FX again, so a layer edited in the FX never uploads, and drop the parameters plan
        /// takes out.
        private static void WriteFx(AnimatorServicesContext animators, IndicatorPlan plan, Transform avatarRoot)
        {
            var fx = animators.ControllerContext.Controllers[VRCAvatarDescriptor.AnimLayerType.FX];
            var writeDefaults = GetWriteDefaults(fx);
            // RemoveLayer misses the layers NDMF cloned from the slot, which it files without a priority.
            fx.RemoveLayers(l => IndicatorApplier.IsOurs(l.Name));

            fx.Parameters = fx.Parameters.RemoveRange(plan.fxParametersToRemove.Concat(plan.fxParametersToRetype));
            if (plan.layers.Count > 0)
            {
                AddLayers(animators, fx, plan, avatarRoot, writeDefaults);
            }
        }

        /// Without their layers the indicators would upload lit for everyone, so they don't upload at all.
        private static void LeaveOutIndicators(HapticsSetup setup, string reason)
        {
            Debug.LogWarning($"[bHaptics] Indicators were left out of the upload: {reason}", setup);
            foreach (var device in setup.devices)
            {
                // A device of another avatar still points at the originals.
                if (device.pcIndicatorObject != null && device.pcIndicatorObject.transform.IsChildOf(setup.transform))
                {
                    Object.DestroyImmediate(device.pcIndicatorObject);
                }
            }
        }

        /// Write the layers with AAC into a controller in memory, then move them and their parameters into fx.
        private static void AddLayers(AnimatorServicesContext animators, VirtualAnimatorController fx, IndicatorPlan plan, Transform avatarRoot, bool writeDefaults)
        {
            var written = new AnimatorController();
            // The writer follows the type the FX declares IsLocal with. The setter, unlike AddParameter, records no Undo.
            if (fx.Parameters.TryGetValue(IndicatorPlanner.IsLocal, out var isLocal))
            {
                written.parameters = new[] { new AnimatorControllerParameter { name = IndicatorPlanner.IsLocal, type = isLocal.type } };
            }

            IndicatorApplier.LayerWriter(written, plan.layers, avatarRoot, writeDefaults);
            // NDMF clones what it needs, so the controller in memory can go.
            var clone = animators.ControllerContext.Clone(written);
            Object.DestroyImmediate(written);
            fx.Parameters = fx.Parameters.SetItems(clone.Parameters.Where(p => !fx.Parameters.ContainsKey(p.Key)));
            foreach (var layer in clone.Layers.ToList())
            {
                fx.AddLayer(LayerPriority.Default, layer);
            }
        }

        /// Returns the Write Defaults most of the FX's own states use, as Apply does; off when it has none.
        private static bool GetWriteDefaults(VirtualAnimatorController fx)
        {
            var states = fx.Layers.Where(l => !IndicatorApplier.IsOurs(l.Name) && l.StateMachine != null)
                .SelectMany(l => l.StateMachine.States).Select(s => s.State).Where(s => s != null).ToList();
            return states.Count(s => s.WriteDefaultValues) > states.Count / 2f;
        }

        /// Point descriptor at a copy of the parameters in memory with our Bools, and at a copy of VRChat's default
        /// menu when the plan needs one; NDMF saves both with the build.
        private static void WriteParameters(VRCAvatarDescriptor descriptor, IndicatorPlan plan)
        {
            if (!plan.ChangesParameters)
            {
                return;
            }

            var source = IndicatorPlanner.GetSourceParameters(plan);
            var parameters = Object.Instantiate(source);
            parameters.name = source.name;
            IndicatorApplier.WriteBools(plan, parameters);
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
            if (plan.copiesDefaultMenu)
            {
                var menu = Object.Instantiate(AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(IndicatorPlanner.DefaultMenuPath));
                menu.Parameters = parameters;
                descriptor.expressionsMenu = menu;
            }
        }
    }
}
