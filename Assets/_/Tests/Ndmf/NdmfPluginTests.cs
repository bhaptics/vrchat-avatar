using nadena.dev.ndmf;
using nadena.dev.ndmf.config;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;

namespace bHaptics.VRChatAvatar.Tests
{
    /// The NDMF plugin through NDMF's own processing, on a non-Humanoid avatar. This assembly compiles only with NDMF.
    public class NdmfPluginTests
    {
        private GameObject avatar;
        private HapticsSetup setup;
        private DeviceDefinition definition;

        [SetUp]
        public void SetUp()
        {
            avatar = new GameObject("Avatar");
            avatar.AddComponent<VRCAvatarDescriptor>();
            setup = avatar.AddComponent<HapticsSetup>();
            definition = ScriptableObject.CreateInstance<DeviceDefinition>();
            definition.displayName = "Test";
            definition.bone = HumanBodyBones.Head;
            definition.pc = new[] { CreateNode("bOSC/v2/Head/0") };
            definition.quest = new[] { CreateNode("bOSC/v2m/Head/0") };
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

        /// Read the build target here rather than through Platforms, so the tests don't check Platforms with itself.
        private static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target == BuildTarget.Android || target == BuildTarget.iOS;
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
