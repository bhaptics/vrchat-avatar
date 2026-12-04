using System;
using System.Linq;
using System.Text.RegularExpressions;
using com.vrcfury.api;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace bHaptics.VRChatAvatar.Tests
{
    /// The callback that runs before VRCFury, on a non-Humanoid avatar; VRCFury's own build isn't run. This assembly
    /// compiles only with VRCFury.
    public class VRCFuryBuildCallbackTests
    {
        private const string Bool = "bHaptics/Head/0";

        private GameObject avatar;
        private VRCAvatarDescriptor descriptor;
        private HapticsSetup setup;
        private DeviceDefinition definition;
        private Func<bool> buildSelectsSets;

        [SetUp]
        public void SetUp()
        {
            avatar = new GameObject("Avatar");
            descriptor = avatar.AddComponent<VRCAvatarDescriptor>();
            setup = avatar.AddComponent<HapticsSetup>();
            definition = CreateDefinition();
            // NDMF's Apply on Build comes first when it's on; these tests are the avatar without it.
            buildSelectsSets = Platforms.BuildSelectsSets;
            Platforms.BuildSelectsSets = null;
        }

        [TearDown]
        public void TearDown()
        {
            Platforms.BuildSelectsSets = buildSelectsSets;
            Object.DestroyImmediate(avatar);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void GetBuildTool_WithoutAVRCFuryComponent_IsNull()
        {
            AddDevice();

            Assert.That(GetBuildTool(), Is.Null);
        }

        [Test]
        public void GetBuildTool_WithAVRCFuryComponent_IsVRCFury()
        {
            AddDevice();
            AddVRCFuryComponent();

            Assert.That(GetBuildTool(), Is.EqualTo(Platforms.VRCFury));
        }

        [Test]
        public void GetBuildTool_WithAVRCFuryComponentUnderEditorOnly_IsNull()
        {
            AddDevice();
            AddVRCFuryComponent().tag = "EditorOnly";

            Assert.That(GetBuildTool(), Is.Null);
        }

        [Test]
        public void GetBuildTool_WithOurBoolAlreadyInTheParameters_IsNull()
        {
            AddDevice();
            AddVRCFuryComponent();
            GiveParameters(new VRCExpressionParameters.Parameter { name = Bool, valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true });

            Assert.That(GetBuildTool(), Is.Null, "VRCFury only adds, so an avatar Apply has written to stays with Apply.");
        }

        [Test]
        public void OnPreprocessAvatar_SelectsTheBuildTargetSet()
        {
            var isMobile = IsBuildTargetMobile();
            var device = AddDevice();
            Platforms.SelectUploadedSet(device, !isMobile);
            AddVRCFuryComponent();

            Assert.That(new VRCFuryBuildCallback().OnPreprocessAvatar(avatar), Is.True);

            Assert.That(Platforms.MatchesPlatform(device, isMobile), Is.True);
        }

        [Test]
        public void OnPreprocessAvatar_HandsVRCFuryTheIndicators()
        {
            AddDevice();
            AddVRCFuryComponent();

            new VRCFuryBuildCallback().OnPreprocessAvatar(avatar);

            var added = FindFullController();
            Assert.That(added, Is.Not.Null, "A Full Controller on the avatar root.");
            Assert.That(GetStrings(added, "content.globalParams"), Is.EquivalentTo(new[] { "bOSC/*", "bHaptics/*" }));
            var parameters = (VRCExpressionParameters)added.FindProperty("content.prms.Array.data[0].parameters.objRef").objectReferenceValue;
            Assert.That(parameters.parameters.Select(p => p.name), Is.EqualTo(new[] { Bool }));
            Assert.That(parameters.parameters[0].networkSynced, Is.True);
            Assert.That(parameters.parameters[0].saved, Is.False);

            var controllers = added.FindProperty("content.controllers");
            if (IsBuildTargetMobile())
            {
                Assert.That(controllers.arraySize, Is.EqualTo(0), "A Quest build declares the Bools without layers.");
                return;
            }

            Assert.That(controllers.arraySize, Is.EqualTo(1));
            var written = (AnimatorController)controllers.GetArrayElementAtIndex(0).FindPropertyRelative("controller.objRef").objectReferenceValue;
            Assert.That(written.layers.Select(l => l.name), Is.EqualTo(new[] { Bool }));
            Assert.That(EditorUtility.IsPersistent(written), Is.False, "Nothing is saved in the project.");
        }

        [Test]
        public void OnPreprocessAvatar_WithoutAVRCFuryComponent_ChangesNothing()
        {
            var isMobile = IsBuildTargetMobile();
            var device = AddDevice();
            Platforms.SelectUploadedSet(device, !isMobile);

            new VRCFuryBuildCallback().OnPreprocessAvatar(avatar);

            Assert.That(Platforms.MatchesPlatform(device, !isMobile), Is.True);
            Assert.That(FindFullController(), Is.Null);
        }

        [Test]
        public void OnPreprocessAvatar_PastTheBitLimit_LeavesTheIndicatorsOut()
        {
            var device = AddDevice();
            AddVRCFuryComponent();
            GiveParameters(Enumerable.Range(0, 32)
                .Select(i => new VRCExpressionParameters.Parameter { name = $"Mine {i}", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true }).ToArray());
            LogAssert.Expect(LogType.Warning, new Regex("Indicators were left out of the upload"));

            Assert.That(new VRCFuryBuildCallback().OnPreprocessAvatar(avatar), Is.True, "The upload goes ahead without them.");

            Assert.That(device.pcIndicatorObject == null, Is.True);
            Assert.That(FindFullController(), Is.Null);
        }

        private string GetBuildTool()
        {
            return Platforms.GetBuildTool(setup, IndicatorPlanner.Plan(setup, IsBuildTargetMobile()));
        }

        private HapticDevice AddDevice()
        {
            var device = DeviceBuilder.CreateDevice(avatar.transform, definition);
            setup.devices.Add(device);
            Platforms.SelectUploadedSet(device, IsBuildTargetMobile());
            return device;
        }

        /// Add a VRCFury Toggle on a child through VRCFury's public API, as an outfit would carry. Returns the child.
        private GameObject AddVRCFuryComponent()
        {
            var outfit = new GameObject("Outfit");
            outfit.transform.SetParent(avatar.transform, false);
            FuryComponents.CreateToggle(outfit);
            return outfit;
        }

        private void GiveParameters(params VRCExpressionParameters.Parameter[] list)
        {
            var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            parameters.parameters = list;
            descriptor.customExpressions = true;
            descriptor.expressionParameters = parameters;
        }

        /// Returns the Full Controller the callback added on the avatar root, read as serialized data since VRCFury's
        /// types are internal; null when there is none.
        private SerializedObject FindFullController()
        {
            var type = Type.GetType("VF.Model.VRCFury, VRCFury");
            return avatar.GetComponents(type).Select(component => new SerializedObject(component))
                .FirstOrDefault(serialized => serialized.FindProperty("content").managedReferenceFullTypename.EndsWith("FullController"));
        }

        private static string[] GetStrings(SerializedObject serialized, string path)
        {
            var list = serialized.FindProperty(path);
            return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).stringValue).ToArray();
        }

        /// Read the build target here rather than through Platforms, so the tests don't check Platforms with itself.
        private static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target == BuildTarget.Android || target == BuildTarget.iOS;
        }

        private static DeviceDefinition CreateDefinition()
        {
            var created = ScriptableObject.CreateInstance<DeviceDefinition>();
            created.displayName = "Test";
            created.bone = HumanBodyBones.Head;
            created.pc = new[] { CreateNode("bOSC/v2/Head/0") };
            created.quest = new[] { CreateNode("bOSC/v2m/Head/0") };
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
