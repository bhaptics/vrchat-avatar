using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;

namespace bHaptics.VRChatAvatar.Tests
{
    /// The planner on a non-Humanoid avatar with one two-node device; the FX layers are built by hand the way Apply writes them.
    public class IndicatorPlannerTests
    {
        private static readonly string[] Bools = IndicatorTestKit.Bools;

        private GameObject avatar;
        private VRCAvatarDescriptor descriptor;
        private HapticsSetup setup;
        private DeviceDefinition definition;
        private HapticDevice device;
        private System.Func<Transform, System.Collections.Generic.IEnumerable<(string name, int bits)>> otherToolsParameters;

        [SetUp]
        public void SetUp()
        {
            // The NDMF assembly fills this when NDMF is installed; tests that fake it get it back in TearDown.
            otherToolsParameters = IndicatorPlanner.OtherToolsParameters;
            avatar = new GameObject("Avatar");
            descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
            setup = avatar.AddComponent<HapticsSetup>();
            definition = IndicatorTestKit.CreateDefinition();
            device = HapticsSetupActions.AddDevice(setup, definition);
        }

        [TearDown]
        public void TearDown()
        {
            IndicatorPlanner.OtherToolsParameters = otherToolsParameters;
            // In-memory assets the tests gave the descriptor.
            Object.DestroyImmediate(IndicatorPlanner.FindFx(descriptor));
            Object.DestroyImmediate(descriptor.expressionParameters);
            Object.DestroyImmediate(avatar);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void WithoutFx_PlansEveryLayerAndBool()
        {
            // The cost of VRChat's defaults depends on the SDK: 3.10.0's hold 13 unnamed Ints more than 3.10.2's.
            var defaults = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(IndicatorPlanner.DefaultParametersPath);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.fx, Is.Null);
            Assert.That(plan.layersToAdd, Is.EqualTo(Bools));
            Assert.That(plan.boolsToAdd, Is.EqualTo(Bools));
            Assert.That(plan.bitsBefore, Is.EqualTo(defaults.CalcTotalCost()));
            Assert.That(plan.bitsAfter, Is.EqualTo(plan.bitsBefore + 2));
            Assert.That(plan.layers.Select(l => l.bonePath), Is.EqualTo(new[] { "bHaptics Test/Offset/Receivers/Indicator/Head_0", "bHaptics Test/Offset/Receivers/Indicator/Head_1" }));
            Assert.That(plan.copiesDefaultMenu, Is.True);
            Assert.That(plan.blockers, Is.Empty);
        }

        [Test]
        public void AfterApply_IsUpToDate()
        {
            GiveAppliedFxAndParameters();

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.IsUpToDate, Is.True);
            Assert.That(plan.bitsAfter, Is.EqualTo(plan.bitsBefore));
        }

        [Test]
        public void RenamedIndicator_ReplacesItsLayers()
        {
            GiveAppliedFxAndParameters();
            device.indicatorObject.name = "Lights";

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToReplace, Is.EquivalentTo(Bools));
            Assert.That(plan.ChangesParameters, Is.False);
        }

        [Test]
        public void HiddenIndicator_RemovesItsLayersAndBools()
        {
            GiveAppliedFxAndParameters();
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToRemove, Is.EquivalentTo(Bools));
            Assert.That(plan.boolsToRemove, Is.EquivalentTo(Bools));
            Assert.That(plan.bitsAfter, Is.EqualTo(plan.bitsBefore - 2));
        }

        [Test]
        public void PlanRemoval_TakesEverythingOfOursOut()
        {
            GiveAppliedFxAndParameters();

            var plan = IndicatorPlanner.PlanRemoval(setup);

            Assert.That(plan.layers, Is.Empty);
            Assert.That(plan.bools, Is.Empty);
            Assert.That(plan.layersToRemove, Is.EquivalentTo(Bools));
            Assert.That(plan.boolsToRemove, Is.EquivalentTo(Bools));
            Assert.That(plan.fxParametersToRemove, Does.Contain("bOSC/v2/Head/1/others").And.Contain("bHaptics/Head/0"));
        }

        [Test]
        public void LegacyFx_DeletesItsLayersAndOldPrefixes_AndRetypesBoolReceivers()
        {
            var fx = new AnimatorController();
            fx.AddLayer("bHapticsOSC__Head/0");
            fx.AddParameter("bOSC/v2/Head/0/self", AnimatorControllerParameterType.Bool);
            fx.AddParameter("bOSC_v1_Head_0", AnimatorControllerParameterType.Float);
            fx.AddParameter("bHapticsOSC_Head_0", AnimatorControllerParameterType.Bool);
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.legacyLayersToRemove, Is.EqualTo(new[] { "bHapticsOSC__Head/0" }));
            Assert.That(plan.fxParametersToRetype, Is.EqualTo(new[] { "bOSC/v2/Head/0/self" }));
            Assert.That(plan.fxParametersToRemove, Is.EquivalentTo(new[] { "bOSC_v1_Head_0", "bHapticsOSC_Head_0" }));
        }

        [Test]
        public void MissingIndicator_Blocks()
        {
            Object.DestroyImmediate(device.indicatorObject);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.blockers, Has.Some.Contains("indicator is missing"));
        }

        [Test]
        public void AMergeAnimatorReplacingTheFx_Blocks()
        {
            AddMergeAnimator(avatar, "Replace", VRCAvatarDescriptor.AnimLayerType.FX);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.blockers, Has.Some.Contains("replaces the FX"));
        }

        [Test]
        public void AMergeAnimatorAppendingToTheFx_DoesntBlock()
        {
            AddMergeAnimator(avatar, "Append", VRCAvatarDescriptor.AnimLayerType.FX);

            Assert.That(IndicatorPlanner.Plan(setup).blockers, Is.Empty);
        }

        [Test]
        public void AMergeAnimatorReplacingAnotherLayer_DoesntBlock()
        {
            AddMergeAnimator(avatar, "Replace", VRCAvatarDescriptor.AnimLayerType.Gesture);

            Assert.That(IndicatorPlanner.Plan(setup).blockers, Is.Empty);
        }

        [Test]
        public void AMergeAnimatorReplacingTheFx_UnderEditorOnly_DoesntBlock()
        {
            var child = new GameObject("Outfit") { tag = "EditorOnly" };
            child.transform.SetParent(avatar.transform, false);
            AddMergeAnimator(child, "Replace", VRCAvatarDescriptor.AnimLayerType.FX);

            Assert.That(IndicatorPlanner.Plan(setup).blockers, Is.Empty);
        }

        [Test]
        public void ADeviceUnderEditorOnly_GetsNoIndicator()
        {
            device.deviceRoot.tag = "EditorOnly";

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.blockers, Is.Empty);
            Assert.That(plan.bools, Is.Empty);
        }

        [Test]
        public void ADeviceWhoseRootIsGone_GetsNoIndicator()
        {
            Object.DestroyImmediate(device.deviceRoot.gameObject);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.blockers, Is.Empty);
            Assert.That(plan.bools, Is.Empty);
        }

        [Test]
        public void BoolsOnly_DeclaresTheBoolsWithoutTheIndicator()
        {
            Object.DestroyImmediate(device.indicatorObject);

            var plan = IndicatorPlanner.PlanBoolsOnly(setup);

            Assert.That(plan.blockers, Is.Empty);
            Assert.That(plan.layers, Is.Empty);
            Assert.That(plan.bools, Is.EqualTo(Bools));
        }

        [Test]
        public void PastTheBitLimit_Blocks()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            // 255 bits of the avatar's own: 31 synced Ints and 7 synced Bools.
            parameters.parameters = Enumerable.Range(0, 31).Select(i => Parameter($"Int{i}", VRCExpressionParameters.ValueType.Int))
                .Concat(Enumerable.Range(0, 7).Select(i => Parameter($"Bool{i}", VRCExpressionParameters.ValueType.Bool))).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.bitsBefore, Is.EqualTo(255));
            Assert.That(plan.bitsAfter, Is.EqualTo(257));
            Assert.That(plan.blockers, Has.Some.Contains("257 of 256"));
        }

        [Test]
        public void AtTheBitLimit_DoesNotBlock()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            // 254 bits of the avatar's own: 31 synced Ints and 6 synced Bools.
            parameters.parameters = Enumerable.Range(0, 31).Select(i => Parameter($"Int{i}", VRCExpressionParameters.ValueType.Int))
                .Concat(Enumerable.Range(0, 6).Select(i => Parameter($"Bool{i}", VRCExpressionParameters.ValueType.Bool))).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.bitsAfter, Is.EqualTo(256));
            Assert.That(plan.blockers, Is.Empty);
        }

        [Test]
        public void OtherToolsParameters_CountTowardTheBitLimit()
        {
            // The avatar's 24 bits and 231 another tool adds leave room for one of the two Bools.
            Give24BitsOfParameters();
            IndicatorPlanner.OtherToolsParameters = _ => new[] { ("Theirs", 231) };

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.bitsBefore, Is.EqualTo(255));
            Assert.That(plan.bitsAfter, Is.EqualTo(257));
            Assert.That(plan.blockers, Has.Some.Contains("257 of 256 bits, 231 of them from other tools"));
        }

        [Test]
        public void OtherToolsParameters_DeclaredAlready_CountOnce()
        {
            // VRCEmote is one of the avatar's own, and the Bool is ours.
            Give24BitsOfParameters();
            IndicatorPlanner.OtherToolsParameters = _ => new[] { ("VRCEmote", 8), (Bools[0], 1), ("Theirs", 2) };

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.bitsBefore, Is.EqualTo(26));
            Assert.That(plan.bitsAfter, Is.EqualTo(28));
        }

        [Test]
        public void IndicatorsWithoutTheirLayers_UploadLit()
        {
            Assert.That(IndicatorPlanner.Plan(setup).LeavesIndicatorsLit, Is.True);

            GiveAppliedFxAndParameters();

            Assert.That(IndicatorPlanner.Plan(setup).LeavesIndicatorsLit, Is.False);
        }

        [Test]
        public void ParametersAUserLayerReads_Stay()
        {
            var fx = new AnimatorController();
            foreach (var name in new[] { "bOSC/v2/Head/0/self", "bOSC/v2/Head/0/others", "bOSC/v2/Head/1/self", "bOSC/v2/Head/1/others", "bOSC_v1_Head_0" })
            {
                fx.AddParameter(name, AnimatorControllerParameterType.Float);
            }

            fx.AddParameter(Bools[0], AnimatorControllerParameterType.Bool);
            fx.AddLayer("Mine");
            var machine = fx.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            var blush = idle.AddTransition(machine.AddState("Blush"));
            blush.AddCondition(AnimatorConditionMode.Greater, 0.1f, "bOSC/v2/Head/0/self");
            blush.AddCondition(AnimatorConditionMode.Greater, 0.1f, "bOSC_v1_Head_0");
            blush.AddCondition(AnimatorConditionMode.If, 0f, Bools[0]);
            var glow = new BlendTree { blendParameter = "bOSC/v2/Head/0/others" };
            glow.AddChild(new AnimationClip());
            machine.AddState("Glow").motion = glow;
            idle.AddStateMachineBehaviour<VRCAvatarParameterDriver>().parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Copy,
                source = "bOSC/v2/Head/1/self",
                name = "Mine/Copy",
            });
            // A legacy layer reading a receiver doesn't keep it.
            fx.AddLayer("bHapticsOSC__Head/1");
            var legacy = fx.layers[1].stateMachine;
            legacy.AddState("Off").AddTransition(legacy.AddState("On")).AddCondition(AnimatorConditionMode.Greater, 0.1f, "bOSC/v2/Head/1/others");
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            var plan = IndicatorPlanner.Plan(setup);

            // The legacy schema goes whoever reads it, and our Bool stays.
            Assert.That(plan.fxParametersToRemove, Is.EquivalentTo(new[] { "bOSC/v2/Head/1/others", "bOSC_v1_Head_0" }));
        }

        [Test]
        public void ParametersReadInSubStateMachinesAndNestedTrees_Stay()
        {
            var fx = new AnimatorController();
            var read = new[] { "bOSC/v2/Head/0/self", "bOSC/v2/Head/0/others", "bOSC/v2/Head/1/self" };
            foreach (var name in read.Append("bOSC/v2/Head/1/others"))
            {
                fx.AddParameter(name, AnimatorControllerParameterType.Float);
            }

            fx.AddLayer("Mine");
            var inner = fx.layers[0].stateMachine.AddStateMachine("Outer").AddStateMachine("Inner");
            var idle = inner.AddState("Idle");
            idle.AddTransition(inner.AddState("Blush")).AddCondition(AnimatorConditionMode.Greater, 0.1f, read[0]);
            var nested = new BlendTree { blendType = BlendTreeType.Direct };
            nested.AddChild(new AnimationClip());
            var children = nested.children;
            children[0].directBlendParameter = read[1];
            nested.children = children;
            var glow = new BlendTree();
            glow.AddChild(nested);
            idle.motion = glow;
            idle.speedParameterActive = true;
            idle.speedParameter = read[2];
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.fxParametersToRemove, Is.EqualTo(new[] { "bOSC/v2/Head/1/others" }));
        }

        [Test]
        public void OurBoolsOfAnotherTypeOrUnsynced_AreFixed()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = new[]
            {
                Parameter(Bools[0], VRCExpressionParameters.ValueType.Int),
                new VRCExpressionParameters.Parameter { name = Bools[1], valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = false },
            };
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.boolsToFix, Is.EquivalentTo(Bools));
            Assert.That(plan.boolsToAdd, Is.Empty);
            // The parameters have no menu, but only adding Bools needs one.
            Assert.That(plan.copiesDefaultMenu, Is.False);
            // A synced Int (8 bits) becomes a Bool (1), and the unsynced Bool starts costing 1.
            Assert.That(plan.bitsBefore, Is.EqualTo(8));
            Assert.That(plan.bitsAfter, Is.EqualTo(2));
        }

        [Test]
        public void BitWidthsOfTheirOwn_Count()
        {
            // By name: SDK 3.10.5 and older have no bit widths.
            var bitWidth = typeof(VRCExpressionParameters.Parameter).GetField("bitWidth");
            if (bitWidth == null)
            {
                Assert.Ignore("This VRChat SDK has no bit widths.");
            }

            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = new[]
            {
                Parameter("Mine", VRCExpressionParameters.ValueType.Float),
                Parameter(Bools[0], VRCExpressionParameters.ValueType.Int),
                Parameter(Bools[1], VRCExpressionParameters.ValueType.Bool),
            };
            foreach (var parameter in parameters.parameters)
            {
                bitWidth.SetValue(parameter, (byte)4);
            }

            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            // The Float and the Int take 4 each, a Bool always 1; then the Int becomes a Bool.
            Assert.That(plan.bitsBefore, Is.EqualTo(9));
            Assert.That(plan.bitsAfter, Is.EqualTo(6));
        }

        [Test]
        public void Planning_LeavesTheSourceParametersAlone()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            // One of the avatar's own and, of ours, one to fix and one to remove; the plan adds the second Bool.
            parameters.parameters = new[]
            {
                Parameter("Mine", VRCExpressionParameters.ValueType.Int),
                Parameter(Bools[0], VRCExpressionParameters.ValueType.Int),
                Parameter("bHaptics/Head/3", VRCExpressionParameters.ValueType.Bool),
            };
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
            var json = EditorJsonUtility.ToJson(parameters);
            var loaded = Resources.FindObjectsOfTypeAll<VRCExpressionParameters>().Length;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.bitsBefore, Is.EqualTo(17));
            Assert.That(plan.bitsAfter, Is.EqualTo(10));
            Assert.That(descriptor.expressionParameters, Is.SameAs(parameters));
            Assert.That(EditorJsonUtility.ToJson(parameters), Is.EqualTo(json));
            // The copy the bits are counted on is gone.
            Assert.That(Resources.FindObjectsOfTypeAll<VRCExpressionParameters>().Length, Is.EqualTo(loaded));
        }

        [Test]
        public void ABrokenLayerOfOurs_IsReplaced()
        {
            GiveAppliedFxAndParameters();
            var fx = IndicatorPlanner.FindFx(descriptor);
            var layers = fx.layers;
            layers[1].stateMachine = null;
            fx.layers = layers;
            // A transition lost from the file loads as null.
            Object.DestroyImmediate(layers[0].stateMachine.states[0].state.transitions[0]);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToReplace, Does.Contain(layers[1].name));
            Assert.That(plan.layersToReplace, Does.Contain(layers[0].name));
        }

        [Test]
        public void AnOverrideControllerInTheFxSlot_Blocks()
        {
            var fx = new AnimatorOverrideController();
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            try
            {
                var plan = IndicatorPlanner.Plan(setup);

                Assert.That(plan.blockers, Has.Some.Contains("Override Controller"));
                Assert.That(plan.ChangesFx, Is.False);
                Assert.That(plan.LeavesIndicatorsLit, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(fx);
            }
        }

        [Test]
        public void PlanRemoval_WithAnOverrideController_StillTakesOurBoolsOut()
        {
            var fx = new AnimatorOverrideController();
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Bools.Select(name => Parameter(name, VRCExpressionParameters.ValueType.Bool)).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
            try
            {
                var plan = IndicatorPlanner.PlanRemoval(setup);

                Assert.That(plan.blockers, Is.Empty);
                Assert.That(plan.ChangesFx, Is.False);
                Assert.That(plan.boolsToRemove, Is.EquivalentTo(Bools));
            }
            finally
            {
                Object.DestroyImmediate(fx);
            }
        }

        [Test]
        public void ClipsForAnotherScale_AreReplaced()
        {
            GiveAppliedFxAndParameters();
            var layers = IndicatorPlanner.Plan(setup).layers;
            var fx = IndicatorPlanner.FindFx(descriptor);
            // On lit at another size, and Off that doesn't hide.
            fx.layers.First(l => l.name == Bools[0]).stateMachine.states.First(s => s.state.name == "On").state.motion = ScaleClip(layers.First(l => l.name == Bools[0]).bonePath, 2f);
            fx.layers.First(l => l.name == Bools[1]).stateMachine.states.First(s => s.state.name == "Off").state.motion = ScaleClip(layers.First(l => l.name == Bools[1]).bonePath, 1f);

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToReplace, Is.EquivalentTo(Bools));
        }

        [Test]
        public void AnIndicatorWithoutItsMeshOrBindposes_IsMissing()
        {
            var renderer = device.indicatorObject.GetComponent<SkinnedMeshRenderer>();
            var mesh = Object.Instantiate(renderer.sharedMesh);
            mesh.bindposes = mesh.bindposes.Take(1).ToArray();
            try
            {
                foreach (var broken in new[] { null, mesh })
                {
                    renderer.sharedMesh = broken;
                    Assert.That(IndicatorPlanner.Plan(setup).blockers, Has.Some.Contains("indicator is missing"));
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BonesThePlayingFxScaled_StayUpToDate()
        {
            GiveAppliedFxAndParameters();
            // In Play Mode the Off clips scale the bones to 0.
            foreach (var bone in device.indicatorObject.GetComponent<SkinnedMeshRenderer>().bones)
            {
                bone.localScale = Vector3.zero;
            }

            Assert.That(IndicatorPlanner.Plan(setup).IsUpToDate, Is.True);
        }

        [Test]
        public void PastTheBitLimitAlready_StillLetsOursGo()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            // 266 bits: 33 synced Ints of the avatar's own, and our two Bools; still past 256 after ours go.
            parameters.parameters = Enumerable.Range(0, 33).Select(i => Parameter($"Int{i}", VRCExpressionParameters.ValueType.Int))
                .Concat(Bools.Select(name => Parameter(name, VRCExpressionParameters.ValueType.Bool))).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var removal = IndicatorPlanner.PlanRemoval(setup);
            var apply = IndicatorPlanner.Plan(setup);

            Assert.That(removal.bitsAfter, Is.EqualTo(264));
            Assert.That(removal.blockers, Is.Empty);
            Assert.That(apply.bitsAfter, Is.EqualTo(266));
            Assert.That(apply.blockers, Is.Empty);
        }

        [Test]
        public void BoolConditionsOnAnIsLocalDeclaredAsFloat_AreReplaced()
        {
            GiveAppliedFxAndParameters();
            var fx = IndicatorPlanner.FindFx(descriptor);
            var parameters = fx.parameters;
            parameters.First(p => p.name == IndicatorPlanner.IsLocal).type = AnimatorControllerParameterType.Float;
            fx.parameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToReplace, Is.EquivalentTo(Bools));
        }

        [Test]
        public void AnyFxChange_RewritesEveryLayerOfOurs()
        {
            GiveAppliedFxAndParameters();
            Assert.That(IndicatorPlanner.Plan(setup).LayersRewritten, Is.EqualTo(0));

            IndicatorPlanner.FindFx(descriptor).AddLayer("bHapticsOSC__Head/0");
            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.layersToReplace, Is.Empty);
            Assert.That(plan.LayersRewritten, Is.EqualTo(Bools.Length));
        }

        [Test]
        public void ABHapticsParameterOfTheUsers_Stays()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Bools.Concat(new[] { "bHaptics/Mine", "bHaptics/Mine/1", "bHaptics/Head/3" })
                .Select(name => Parameter(name, VRCExpressionParameters.ValueType.Bool)).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.boolsToRemove, Is.EqualTo(new[] { "bHaptics/Head/3" }));
        }

        [Test]
        public void SavedBoolsOfOurs_AreFixed()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Bools.Select(name => Parameter(name, VRCExpressionParameters.ValueType.Bool)).ToArray();
            parameters.parameters[1].saved = true;
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;

            var plan = IndicatorPlanner.Plan(setup);

            Assert.That(plan.boolsToFix, Is.EqualTo(new[] { Bools[1] }));
            Assert.That(plan.bitsAfter, Is.EqualTo(plan.bitsBefore));
        }

        /// Add Modular Avatar's Merge Animator by name, as the planner finds it.
        private static void AddMergeAnimator(GameObject target, string mode, VRCAvatarDescriptor.AnimLayerType layerType)
        {
            var type = System.Type.GetType("nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator, nadena.dev.modular-avatar.core");
            if (type == null)
            {
                Assert.Ignore("Modular Avatar isn't installed.");
            }

            var merge = target.AddComponent(type);
            var modeField = type.GetField("mergeAnimatorMode");
            modeField.SetValue(merge, System.Enum.Parse(modeField.FieldType, mode));
            type.GetField("layerType").SetValue(merge, layerType);
        }

        /// A synced, unsaved parameter, as Apply declares ours; the SDK's default would save it.
        private static VRCExpressionParameters.Parameter Parameter(string name, VRCExpressionParameters.ValueType type)
        {
            return new VRCExpressionParameters.Parameter { name = name, valueType = type, networkSynced = true, saved = false };
        }

        /// Put into the descriptor in-memory parameters that cost 24 bits, VRCEmote among them.
        private void Give24BitsOfParameters()
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = new[]
            {
                Parameter("VRCEmote", VRCExpressionParameters.ValueType.Int),
                Parameter("VRCFaceBlendH", VRCExpressionParameters.ValueType.Float),
                Parameter("VRCFaceBlendV", VRCExpressionParameters.ValueType.Float),
            };
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
        }

        /// Put into the descriptor an in-memory FX holding the layers as Apply writes them, and parameters declaring the Bools.
        private void GiveAppliedFxAndParameters()
        {
            var fx = new AnimatorController();
            fx.AddParameter(IndicatorPlanner.IsLocal, AnimatorControllerParameterType.Bool);
            foreach (var layer in IndicatorPlanner.Plan(setup).layers)
            {
                fx.AddParameter(layer.name, AnimatorControllerParameterType.Bool);
                foreach (var receiver in layer.receivers)
                {
                    fx.AddParameter(receiver, AnimatorControllerParameterType.Float);
                }

                fx.AddLayer(layer.name);
                var machine = fx.layers.Last().stateMachine;
                var off = machine.AddState("Off");
                var on = machine.AddState("On");
                off.motion = ScaleClip(layer.bonePath, 0f);
                on.motion = ScaleClip(layer.bonePath, 1f);
                foreach (var receiver in layer.receivers)
                {
                    var lit = off.AddTransition(on);
                    lit.AddCondition(AnimatorConditionMode.If, 0f, IndicatorPlanner.IsLocal);
                    lit.AddCondition(AnimatorConditionMode.Greater, 0.01f, receiver);
                }

                var remote = off.AddTransition(on);
                remote.AddCondition(AnimatorConditionMode.IfNot, 0f, IndicatorPlanner.IsLocal);
                remote.AddCondition(AnimatorConditionMode.If, 0f, layer.name);
            }

            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Bools.Select(name => Parameter(name, VRCExpressionParameters.ValueType.Bool)).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
        }

        private static AnimationClip ScaleClip(string path, float scale)
        {
            var clip = new AnimationClip();
            foreach (var axis in new[] { "x", "y", "z" })
            {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), $"m_LocalScale.{axis}"), AnimationCurve.Constant(0f, 0f, scale));
            }

            return clip;
        }
    }
}
