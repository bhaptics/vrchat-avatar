using System.Linq;
using System.Text.RegularExpressions;
using nadena.dev.ndmf;
using nadena.dev.ndmf.config;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace bHaptics.VRChatAvatar.Tests
{
    /// The NDMF plugin through NDMF's own processing, on a non-Humanoid avatar. This assembly compiles only with NDMF.
    public class NdmfPluginTests
    {
        private const string FxPath = "Assets/_/Tests/Ndmf/NdmfPluginTests.controller";
        private const string Bool = "bHaptics/Head/0";

        private GameObject avatar;
        private VRCAvatarDescriptor descriptor;
        private HapticsSetup setup;
        private DeviceDefinition definition;
        private DeviceDefinition otherDefinition;

        [SetUp]
        public void SetUp()
        {
            avatar = new GameObject("Avatar");
            descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
            setup = avatar.AddComponent<HapticsSetup>();
            definition = CreateDefinition(0);
            otherDefinition = CreateDefinition(1);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(avatar);
            // NDMF saves the in-memory definition the setup references among its temporary assets; cleaning them destroys it.
            AvatarProcessor.CleanTemporaryAssets();
            if (definition != null)
            {
                Object.DestroyImmediate(definition);
            }

            if (otherDefinition != null)
            {
                Object.DestroyImmediate(otherDefinition);
            }

            AssetDatabase.DeleteAsset(FxPath);
        }

        [Test]
        public void ProcessAvatar_KeepsOnlyTheBuildTargetSet()
        {
            var isMobile = IsBuildTargetMobile();
            var device = DeviceBuilder.CreateDevice(avatar.transform, definition);
            setup.devices.Add(device);
            Platforms.SelectUploadedSet(device, !isMobile);

            AvatarProcessor.ProcessAvatar(avatar);

            var kept = isMobile ? device.quest : device.pc;
            var removed = isMobile ? device.pc : device.quest;
            Assert.That(removed == null, Is.True, "NDMF removes the other platform's set as EditorOnly.");
            Assert.That(kept.activeSelf, Is.True);
            Assert.That(kept.tag, Is.EqualTo("Untagged"));
            Assert.That(UploadChecks.GetProblems(avatar.transform, isMobile), Is.Empty);
        }

        [Test]
        public void RunsPasses_InPlayMode_FollowsApplyOnPlay()
        {
            var applyOnBuild = Config.ApplyOnBuild;
            var applyOnPlay = Config.ApplyOnPlay;
            try
            {
                Config.ApplyOnBuild = false;
                Config.ApplyOnPlay = true;
                Assert.That(NdmfPlugin.RunsPasses(true), Is.True);
                Assert.That(NdmfPlugin.RunsPasses(false), Is.False);

                Config.ApplyOnBuild = true;
                Config.ApplyOnPlay = false;
                Assert.That(NdmfPlugin.RunsPasses(true), Is.False);
                Assert.That(NdmfPlugin.RunsPasses(false), Is.True);
            }
            finally
            {
                Config.ApplyOnBuild = applyOnBuild;
                Config.ApplyOnPlay = applyOnPlay;
            }
        }

        [Test]
        public void SelectsSetsInBuild_FollowsApplyOnBuild()
        {
            var applyOnBuild = Config.ApplyOnBuild;
            try
            {
                Config.ApplyOnBuild = false;
                Assert.That(Platforms.SelectsSetsInBuild(), Is.False);

                Config.ApplyOnBuild = true;
                Assert.That(Platforms.SelectsSetsInBuild(), Is.True);
            }
            finally
            {
                Config.ApplyOnBuild = applyOnBuild;
            }
        }

        [Test]
        public void ProcessAvatar_WritesTheIndicatorsIntoTheBuild_SavesNothingInTheProject()
        {
            var isMobile = IsBuildTargetMobile();
            AddDevice(definition);
            var generated = GetGenerated();

            AvatarProcessor.ProcessAvatar(avatar);

            var fx = IndicatorPlanner.FindFx(descriptor);
            Assert.That(fx.layers.Select(l => l.name).Where(n => n.StartsWith("bHaptics/")), Is.EqualTo(isMobile ? new string[0] : new[] { Bool }));
            Assert.That(fx.parameters.Any(p => p.name == "bOSC/v2/Head/0/self" && p.type == AnimatorControllerParameterType.Float), Is.EqualTo(!isMobile));
            Assert.That(descriptor.expressionParameters.parameters.Select(p => p.name), Does.Contain(Bool));
            Assert.That(GetGenerated(), Is.EqualTo(generated));
        }

        [Test]
        public void ProcessAvatar_ReplacesOurLayersInTheFx_LeavesTheAssetAlone()
        {
            var isMobile = IsBuildTargetMobile();
            AddDevice(definition);
            var original = AnimatorController.CreateAnimatorControllerAtPath(FxPath);
            original.AddLayer(Bool);
            // A state, so Modular Avatar doesn't prune it as an empty layer.
            original.layers[1].stateMachine.AddState("Stale");
            GiveFx(original);

            AvatarProcessor.ProcessAvatar(avatar);

            var fx = IndicatorPlanner.FindFx(descriptor);
            Assert.That(fx.layers.Count(l => l.name == Bool), Is.EqualTo(isMobile ? 0 : 1));
            Assert.That(fx.layers.Where(l => l.name == Bool).SelectMany(l => l.stateMachine.states).Select(s => s.state.name), Is.EqualTo(isMobile ? new string[0] : new[] { "Off", "On" }));
            Assert.That(original.layers.Select(l => l.name), Is.EqualTo(new[] { "Base Layer", Bool }));
        }

        [Test]
        public void ProcessAvatar_PastTheBitLimit_LeavesTheIndicatorsOut()
        {
            var device = AddDevice(definition);
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Enumerable.Range(0, 32)
                .Select(i => new VRCExpressionParameters.Parameter { name = $"Mine {i}", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true }).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
            LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));

            AvatarProcessor.ProcessAvatar(avatar);

            Assert.That(device.pcIndicatorObject == null, Is.True);
            Assert.That(descriptor.expressionParameters.parameters.Select(p => p.name), Has.None.StartWith("bHaptics/"));
            var fx = IndicatorPlanner.FindFx(descriptor);
            Assert.That(fx == null || fx.layers.All(l => !l.name.StartsWith("bHaptics/")), Is.True);
        }

        [Test]
        public void ProcessAvatar_PastTheBitLimit_StillTakesOursOutOfTheFx()
        {
            var isMobile = IsBuildTargetMobile();
            AddDevice(definition);
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Enumerable.Range(0, 32)
                .Select(i => new VRCExpressionParameters.Parameter { name = $"Mine {i}", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true }).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
            // What an earlier Apply for the other platform and the legacy package leave in the FX.
            var otherSchema = isMobile ? "bOSC/v2/Head/0/self" : "bOSC/v2m/Head/0/self";
            var original = AnimatorController.CreateAnimatorControllerAtPath(FxPath);
            original.AddLayer(Bool);
            original.AddLayer("bHapticsOSC__Head");
            // A state each, so Modular Avatar doesn't prune them as empty layers.
            original.layers[1].stateMachine.AddState("Stale");
            original.layers[2].stateMachine.AddState("Stale");
            original.AddParameter(otherSchema, AnimatorControllerParameterType.Float);
            GiveFx(original);
            LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));

            AvatarProcessor.ProcessAvatar(avatar);

            var fx = IndicatorPlanner.FindFx(descriptor);
            Assert.That(fx.layers.Select(l => l.name), Has.None.StartWith("bHaptics"));
            Assert.That(fx.parameters.Select(p => p.name), Has.None.EqualTo(otherSchema));
            Assert.That(UploadChecks.GetProblems(avatar.transform, isMobile).Select(p => p.kind), Has.None.EqualTo(UploadChecks.ProblemKind.FxSchema));
        }

        [Test]
        public void ProcessAvatar_WhenOnlyTheLayersCantBeWritten_StillDeclaresTheBools()
        {
            var isMobile = IsBuildTargetMobile();
            var device = AddDevice(definition);
            Object.DestroyImmediate(device.pcIndicatorObject);
            if (!isMobile)
            {
                LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));
            }

            AvatarProcessor.ProcessAvatar(avatar);

            Assert.That(descriptor.expressionParameters.parameters.Select(p => p.name), Does.Contain(Bool));
            Assert.That(IndicatorPlanner.FindFx(descriptor).layers.Select(l => l.name), Has.None.StartWith("bHaptics/"));
        }

        [Test]
        public void ProcessAvatar_ASetupBelowTheRoot_LeavesTheRootsLayersAlone()
        {
            var isMobile = IsBuildTargetMobile();
            AddDevice(definition);
            var nested = new GameObject("Nested");
            nested.transform.SetParent(avatar.transform, false);
            nested.AddComponent<VRCAvatarDescriptor>();
            nested.AddComponent<HapticsSetup>();

            AvatarProcessor.ProcessAvatar(avatar);

            Assert.That(IndicatorPlanner.FindFx(descriptor).layers.Count(l => l.name == Bool), Is.EqualTo(isMobile ? 0 : 1));
        }

        [Test]
        public void ProcessAvatar_KeepsWhatAUserLayerReads()
        {
            AddDevice(definition);
            // A receiver of this build's schema that no indicator reads, and a bHaptics/ parameter of the user's.
            var receiver = IsBuildTargetMobile() ? "bOSC/v2m/Head/3/self" : "bOSC/v2/Head/3/self";
            var original = AnimatorController.CreateAnimatorControllerAtPath(FxPath);
            original.AddParameter(receiver, AnimatorControllerParameterType.Float);
            original.AddParameter("bHaptics/Mine", AnimatorControllerParameterType.Bool);
            var machine = original.layers[0].stateMachine;
            var transition = machine.AddState("Idle").AddTransition(machine.AddState("Touched"));
            transition.AddCondition(AnimatorConditionMode.Greater, 0.5f, receiver);
            transition.AddCondition(AnimatorConditionMode.If, 0f, "bHaptics/Mine");
            GiveFx(original);

            AvatarProcessor.ProcessAvatar(avatar);

            Assert.That(IndicatorPlanner.FindFx(descriptor).parameters.Select(p => p.name), Does.Contain(receiver).And.Contain("bHaptics/Mine"));
        }

        [Test]
        public void ProcessAvatar_LeavesOutOnlyAnEditorOnlyDevice()
        {
            var isMobile = IsBuildTargetMobile();
            AddDevice(definition).deviceRoot.tag = "EditorOnly";
            var shown = AddDevice(otherDefinition);

            AvatarProcessor.ProcessAvatar(avatar);

            var fx = IndicatorPlanner.FindFx(descriptor);
            Assert.That(fx.layers.Select(l => l.name).Where(n => n.StartsWith("bHaptics/")), Is.EqualTo(isMobile ? new string[0] : new[] { "bHaptics/Head/1" }));
            Assert.That(descriptor.expressionParameters.parameters.Select(p => p.name).Where(n => n.StartsWith("bHaptics/")), Is.EqualTo(new[] { "bHaptics/Head/1" }));
            Assert.That(shown.pcIndicatorObject != null, Is.EqualTo(!isMobile));
        }

        [Test]
        public void ProcessAvatar_UnderAMergeAnimatorReplacingTheFx_LeavesTheIndicatorsOut()
        {
            var isMobile = IsBuildTargetMobile();
            var device = AddDevice(definition);
            var type = System.Type.GetType("nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator, nadena.dev.modular-avatar.core");
            if (type == null)
            {
                Assert.Ignore("Modular Avatar isn't installed.");
            }

            var theirs = new AnimatorController();
            theirs.AddLayer("Theirs");
            theirs.layers[0].stateMachine.AddState("Idle");
            var merge = avatar.AddComponent(type);
            type.GetField("animator").SetValue(merge, theirs);
            var modeField = type.GetField("mergeAnimatorMode");
            modeField.SetValue(merge, System.Enum.Parse(modeField.FieldType, "Replace"));
            if (!isMobile)
            {
                LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));
            }

            AvatarProcessor.ProcessAvatar(avatar);

            var layers = IndicatorPlanner.FindFx(descriptor).layers.Select(l => l.name).ToList();
            Assert.That(layers, Does.Contain("Theirs"));
            Assert.That(layers, Has.None.StartWith("bHaptics/"));
            Assert.That(device.pcIndicatorObject == null, Is.True, "An indicator without its layer would show lit.");
            Assert.That(descriptor.expressionParameters.parameters.Select(p => p.name), Does.Contain(Bool));
        }

        [Test]
        public void Plan_CountsTheParametersModularAvatarAdds()
        {
            AddDevice(definition);
            GiveParameters(1);
            AddMaParameters(("Mine 0", "Int", false), ("Theirs", "Int", false), ("Local", "Int", true), ("Animator", "NotSynced", false));
            var applyOnBuild = Config.ApplyOnBuild;
            try
            {
                Config.ApplyOnBuild = true;
                var plan = IndicatorPlanner.Plan(setup, IsBuildTargetMobile());
                // Mine 0 is the avatar's own and the Bool ours, so only Theirs adds bits.
                Assert.That(plan.bitsBefore, Is.EqualTo(16));
                Assert.That(plan.bitsAfter, Is.EqualTo(17));

                // With Apply on Build off, Modular Avatar doesn't run at upload.
                Config.ApplyOnBuild = false;
                Assert.That(IndicatorPlanner.Plan(setup, IsBuildTargetMobile()).bitsBefore, Is.EqualTo(8));
            }
            finally
            {
                Config.ApplyOnBuild = applyOnBuild;
            }
        }

        [Test]
        public void ProcessAvatar_PastTheBitLimitWithModularAvatar_LeavesTheIndicatorsOut()
        {
            AddDevice(definition);
            // 24 bits of the avatar's own and 232 Modular Avatar adds fill the 256 before the Bool.
            GiveParameters(3);
            AddMaParameters(Enumerable.Range(0, 29).Select(i => ($"Theirs {i}", "Int", false)).ToArray());
            var applyOnBuild = Config.ApplyOnBuild;
            try
            {
                Config.ApplyOnBuild = true;
                LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));

                AvatarProcessor.ProcessAvatar(avatar);

                var uploaded = descriptor.expressionParameters;
                Assert.That(uploaded.parameters.Select(p => p.name), Has.None.StartWith("bHaptics/"));
                Assert.That(uploaded.CalcTotalCost(), Is.EqualTo(256));
            }
            finally
            {
                Config.ApplyOnBuild = applyOnBuild;
            }
        }

        [Test]
        public void ParameterInfo_ListsTheIndicatorsBools()
        {
            AddDevice(definition);
            AddDevice(otherDefinition).showIndicator = false;

            var ours = ParameterInfo.ForUI.GetParametersForObject(avatar).Where(p => p.Source == setup).ToList();

            Assert.That(ours.Select(p => p.EffectiveName), Is.EqualTo(new[] { Bool }));
            Assert.That(ours.Select(p => p.BitUsage), Is.EqualTo(new[] { 1 }));
        }

        /// Add a device with the other platform's set selected, so the NDMF pass has to switch it.
        private HapticDevice AddDevice(DeviceDefinition of)
        {
            var device = DeviceBuilder.CreateDevice(avatar.transform, of);
            setup.devices.Add(device);
            Platforms.SelectUploadedSet(device, !IsBuildTargetMobile());
            return device;
        }

        private void GiveFx(AnimatorController fx)
        {
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            // NDMF writes into both arrays; the descriptor's editor fills them on a real avatar.
            descriptor.specialAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
        }

        /// Give the avatar in-memory Expression Parameters of count synced Ints, Mine 0 and on.
        private void GiveParameters(int count)
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = Enumerable.Range(0, count)
                .Select(i => new VRCExpressionParameters.Parameter { name = $"Mine {i}", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true }).ToArray();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
        }

        /// Add Modular Avatar Parameters on a child, by name, so the tests don't depend on Modular Avatar.
        private void AddMaParameters(params (string name, string syncType, bool localOnly)[] entries)
        {
            var type = System.Type.GetType("nadena.dev.modular_avatar.core.ModularAvatarParameters, nadena.dev.modular-avatar.core");
            var configType = System.Type.GetType("nadena.dev.modular_avatar.core.ParameterConfig, nadena.dev.modular-avatar.core");
            if (type == null || configType == null)
            {
                Assert.Ignore("Modular Avatar isn't installed.");
            }

            var outfit = new GameObject("Outfit");
            outfit.transform.SetParent(avatar.transform, false);
            var component = outfit.AddComponent(type);
            var list = (System.Collections.IList)type.GetField("parameters").GetValue(component);
            var syncField = configType.GetField("syncType");
            foreach (var (name, syncType, localOnly) in entries)
            {
                // A boxed struct, so the fields set below stay in the copy the list gets.
                var config = System.Activator.CreateInstance(configType);
                configType.GetField("nameOrPrefix").SetValue(config, name);
                syncField.SetValue(config, System.Enum.Parse(syncField.FieldType, syncType));
                configType.GetField("localOnly").SetValue(config, localOnly);
                list.Add(config);
            }
        }

        private static string[] GetGenerated()
        {
            return AssetDatabase.IsValidFolder(GeneratedAssets.Folder)
                ? AssetDatabase.FindAssets("", new[] { GeneratedAssets.Folder }).Select(AssetDatabase.GUIDToAssetPath).ToArray()
                : new string[0];
        }

        /// Read the build target here rather than through Platforms, so the tests don't check Platforms with itself.
        private static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target == BuildTarget.Android || target == BuildTarget.iOS;
        }

        private static DeviceDefinition CreateDefinition(int number)
        {
            var created = ScriptableObject.CreateInstance<DeviceDefinition>();
            created.displayName = $"Test {number}";
            created.bone = HumanBodyBones.Head;
            created.pc = new[] { CreateNode($"bOSC/v2/Head/{number}") };
            created.quest = new[] { CreateNode($"bOSC/v2m/Head/{number}") };
            // Head_0 to Head_3 are the shipped Head indicator's bones.
            created.pcIndicatorModel = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.bhaptics.vrchat-avatar/Runtime/Meshes/Indicators/HeadIndicator.prefab");
            return created;
        }

        private static DeviceDefinition.Node CreateNode(string address)
        {
            return new DeviceDefinition.Node
            {
                name = "Node 0",
                shape = ContactBase.ShapeType.Sphere,
                radius = 0.05f,
                receivers = new[]
                {
                    new DeviceDefinition.Receiver { address = address + "/self", allowSelf = true, tags = new[] { "Head" } },
                },
            };
        }
    }
}
