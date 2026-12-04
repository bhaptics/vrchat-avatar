using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;

namespace bHaptics.VRChatAvatar.Tests
{
    /// The actions on a non-Humanoid avatar, so the device root sits at the avatar root; PlacementTests covers the bone math.
    public class HapticsSetupActionsTests
    {
        private const string PrefabPath = "Assets/_/Tests/HapticsSetupActionsTests.prefab";
        private const string DefinitionPath = "Assets/_/Tests/HapticsSetupActionsTests.asset";

        private GameObject avatar;
        private HapticsSetup setup;
        private DeviceDefinition definition;
        private int undoGroup;

        [SetUp]
        public void SetUp()
        {
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            avatar = new GameObject("Avatar");
            avatar.AddComponent<VRCAvatarDescriptor>();
            setup = avatar.AddComponent<HapticsSetup>();
            definition = CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            // The runner reverts Undo after the run, and undoing a destroyed component brings back its avatar, which is
            // gone by then; revert while it's here. A new record first drops the redo a final PerformUndo leaves, which
            // Ctrl+Y would replay as orphans; the revert takes it out too.
            Undo.RegisterCompleteObjectUndo(avatar, "Flush Redo");
            Undo.RevertAllDownToGroup(undoGroup);
            Object.DestroyImmediate(avatar);
            AssetDatabase.DeleteAsset(PrefabPath);

            // Prefab tests save the definition as an asset, and deleting the asset destroys it.
            if (!AssetDatabase.DeleteAsset(DefinitionPath))
            {
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void AddDevice_BuildsRootOffsetAndBothSets()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(setup.devices, Is.EqualTo(new[] { device }));
            Assert.That(device.deviceRoot.name, Is.EqualTo("bHaptics Test"));
            Assert.That(device.deviceRoot.parent, Is.EqualTo(avatar.transform));
            Assert.That(device.offset.parent, Is.EqualTo(device.deviceRoot));
            Assert.That(device.offset.GetComponent<DeviceOffset>(), Is.Not.Null);
            Assert.That(device.pc.transform.parent, Is.EqualTo(device.offset));
            Assert.That(device.quest.transform.parent, Is.EqualTo(device.offset));
            Assert.That(device.pc.GetComponentsInChildren<VRCContactReceiver>(true).Length, Is.EqualTo(4));
            Assert.That(device.quest.GetComponentsInChildren<VRCContactReceiver>(true).Length, Is.EqualTo(2));
        }

        [Test]
        public void AddDevice_MeasuresHeadFromTheViewPosition()
        {
            avatar.transform.SetPositionAndRotation(new Vector3(1f, 0f, 2f), Quaternion.Euler(0f, 30f, 0f));
            avatar.GetComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0f, 1.2f, 0.05f);
            definition.kind = DeviceKind.Head;
            definition.position = new Vector3(0f, 0.04f, 0.04f);

            var device = HapticsSetupActions.AddDevice(setup, definition);

            var expected = Placement.GetViewPosition(avatar.transform) + avatar.transform.rotation * definition.position;
            Assert.That(Vector3.Distance(device.deviceRoot.position, expected), Is.LessThan(0.0001f));
        }

        [Test]
        public void AddDevice_ReceiversFollowTheDefinition()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var receivers = device.pc.GetComponentsInChildren<VRCContactReceiver>(true);
            var specs = definition.pc.SelectMany(node => node.receivers).ToArray();
            Assert.That(receivers.Select(r => r.parameter), Is.EqualTo(specs.Select(s => s.address)));
            foreach (var receiver in receivers)
            {
                var spec = specs.Single(s => s.address == receiver.parameter);
                Assert.That(receiver.receiverType, Is.EqualTo(ContactReceiver.ReceiverType.Proximity));
                Assert.That(receiver.localOnly, Is.True);
                Assert.That(receiver.allowSelf, Is.EqualTo(spec.allowSelf));
                Assert.That(receiver.allowOthers, Is.EqualTo(spec.allowOthers));
                Assert.That(receiver.collisionTags, Is.EqualTo(spec.tags));
                Assert.That(receiver.shapeType, Is.EqualTo(ContactBase.ShapeType.Sphere));
                Assert.That(receiver.radius, Is.EqualTo(0.05f));
            }
        }

        [Test]
        public void AddDevice_UploadsOnlyTheBuildTargetSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            AssertUploadsSetFor(device, IsBuildTargetMobile());
        }

        [Test]
        public void AddDevice_UndoRemovesObjectsAndEntry()
        {
            Undo.IncrementCurrentGroup();
            var device = HapticsSetupActions.AddDevice(setup, definition);

            Undo.PerformUndo();

            Assert.That(setup.devices, Is.Empty);
            Assert.That(device.deviceRoot == null, Is.True);
        }

        [Test]
        public void AddDevice_RefusesASecondOfTheSameDefinition()
        {
            HapticsSetupActions.AddDevice(setup, definition);

            LogAssert.Expect(LogType.Warning, new Regex("already on this avatar"));
            var second = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(second, Is.Null);
            Assert.That(setup.devices.Count, Is.EqualTo(1));
            Assert.That(CountDeviceRoots(), Is.EqualTo(1));
        }

        [Test]
        public void AddDevice_RefusesAPrefabAsset()
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(avatar, PrefabPath);
            var assetSetup = asset.GetComponent<HapticsSetup>();

            LogAssert.Expect(LogType.Warning, new Regex("Open the prefab"));
            var device = HapticsSetupActions.AddDevice(assetSetup, definition);

            Assert.That(device, Is.Null);
            Assert.That(assetSetup.devices, Is.Empty);
            Assert.That(CountDeviceRoots(), Is.EqualTo(0));
        }

        [Test]
        public void AddDevice_RefusesASetupOffTheAvatarRoot()
        {
            var child = new GameObject("Armature");
            child.transform.SetParent(avatar.transform, false);
            var childSetup = child.AddComponent<HapticsSetup>();

            LogAssert.Expect(LogType.Warning, new Regex("on the avatar root"));
            var device = HapticsSetupActions.AddDevice(childSetup, definition);

            Assert.That(device, Is.Null);
            Assert.That(childSetup.devices, Is.Empty);
            Assert.That(CountDeviceRoots(), Is.EqualTo(0));
        }

        [Test]
        public void RemoveDevice_DeletesObjectsAndEntry()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var removed = HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(removed, Is.True);
            Assert.That(setup.devices, Is.Empty);
            Assert.That(device.deviceRoot == null, Is.True);
        }

        [Test]
        public void RemoveDevice_DeletesASetMovedOutOfTheDevice()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var movedPc = device.pc;
            movedPc.transform.SetParent(avatar.transform, false);

            HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(movedPc == null, Is.True);
            Assert.That(CountReceivers(), Is.EqualTo(0));
        }

        [Test]
        public void RemoveDevice_UndoBringsBackTheSameObjects()
        {
            var rootId = HapticsSetupActions.AddDevice(setup, definition).deviceRoot.GetInstanceID();
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.RemoveDevice(setup, definition);

            Undo.PerformUndo();

            var device = setup.FindDevice(definition);
            Assert.That(device, Is.Not.Null);
            Assert.That(device.deviceRoot.GetInstanceID(), Is.EqualTo(rootId));
        }

        [Test]
        public void RemoveDevice_DropsTheEntryWhenTheRootIsAlreadyGone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Object.DestroyImmediate(device.deviceRoot.gameObject);

            var removed = HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(removed, Is.True);
            Assert.That(setup.devices, Is.Empty);
        }

        [Test]
        public void RemoveDevice_RefusesADeviceNotOnTheAvatar()
        {
            LogAssert.Expect(LogType.Warning, new Regex("isn't on this avatar"));
            var removed = HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(removed, Is.False);
        }

        [Test]
        public void RemoveDevice_LeavesAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                var removed = HapticsSetupActions.RemoveDevice(setup, definition);

                Assert.That(removed, Is.True);
                Assert.That(setup.devices, Is.Empty);
                Assert.That(pasted.deviceRoot != null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void ResetDevice_RefusesAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                var oldPc = pasted.pc;

                LogAssert.Expect(LogType.Warning, new Regex("on another avatar"));
                var reset = HapticsSetupActions.ResetDevice(setup, definition);

                Assert.That(reset, Is.False);
                Assert.That(oldPc != null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void HasMismatch_LeavesOutAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                Platforms.SelectUploadedSet(pasted, !IsBuildTargetMobile());

                Assert.That(Platforms.HasMismatch(setup, IsBuildTargetMobile()), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void ResetDevice_ReplacesBothSets()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var oldPc = device.pc;
            var oldQuest = device.quest;

            var reset = HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(reset, Is.True);
            Assert.That(oldPc == null && oldQuest == null, Is.True);
            Assert.That(device.pc.transform.parent, Is.EqualTo(device.offset));
            Assert.That(device.quest.transform.parent, Is.EqualTo(device.offset));
            Assert.That(CountReceivers(), Is.EqualTo(6));
        }

        [Test]
        public void ResetDevice_KeepsOtherChildrenOfTheOffset()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var userObject = new GameObject("User Object").transform;
            userObject.SetParent(device.offset, false);

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(userObject != null, Is.True);
            Assert.That(userObject.parent, Is.EqualTo(device.offset));
        }

        [Test]
        public void ResetDevice_DeletesASetMovedOutOfTheOffset()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var movedPc = device.pc;
            movedPc.transform.SetParent(avatar.transform, false);

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(movedPc == null, Is.True);
            Assert.That(CountReceivers(), Is.EqualTo(6));
        }

        [Test]
        public void ResetDevice_KeepsAGlovesHandNodesOnTheOffset()
        {
            // Without a Humanoid rig every glove node stays on the hand, which is the avatar root here.
            definition.kind = DeviceKind.Glove;
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var before = device.pc.transform.GetChild(0).position;
            device.offset.localPosition = new Vector3(0f, 0.1f, 0f);

            HapticsSetupActions.ResetDevice(setup, definition);

            var expected = before + (device.offset.position - device.deviceRoot.position);
            Assert.That(Vector3.Distance(device.pc.transform.GetChild(0).position, expected), Is.LessThan(0.0001f));
        }

        [Test]
        public void ResetDevice_UndoBringsBackTheOldSets()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var pcId = device.pc.GetInstanceID();
            var questId = device.quest.GetInstanceID();
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.ResetDevice(setup, definition);

            Undo.PerformUndo();

            var restored = setup.FindDevice(definition);
            Assert.That(restored.pc.GetInstanceID(), Is.EqualTo(pcId));
            Assert.That(restored.quest.GetInstanceID(), Is.EqualTo(questId));
            Assert.That(CountReceivers(), Is.EqualTo(6));
        }

        [Test]
        public void ResetDevice_RedoBringsBackTheNewSets()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.ResetDevice(setup, definition);
            var device = setup.FindDevice(definition);
            var pcId = device.pc.GetInstanceID();
            var questId = device.quest.GetInstanceID();

            Undo.PerformUndo();
            Undo.PerformRedo();

            var redone = setup.FindDevice(definition);
            Assert.That(redone.pc != null && redone.pc.GetInstanceID() == pcId, Is.True);
            Assert.That(redone.quest != null && redone.quest.GetInstanceID() == questId, Is.True);
            Assert.That(redone.pc.transform.parent, Is.EqualTo(redone.offset));
            Assert.That(CountReceivers(), Is.EqualTo(6));
        }

        [Test]
        public void ResetDevice_RefusesWithoutAnOffset()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Object.DestroyImmediate(device.deviceRoot.gameObject);

            LogAssert.Expect(LogType.Warning, new Regex("has no Offset"));
            var reset = HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(reset, Is.False);
        }

        [Test]
        public void SwitchReceiverSets_UploadsTheBuildTargetSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, !IsBuildTargetMobile());

            var switched = HapticsSetupActions.SwitchReceiverSets(setup);

            Assert.That(switched, Is.EqualTo(1));
            AssertUploadsSetFor(device, IsBuildTargetMobile());
        }

        [Test]
        public void SwitchReceiverSets_LeavesMatchingDevicesAlone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var switched = HapticsSetupActions.SwitchReceiverSets(setup);

            Assert.That(switched, Is.EqualTo(0));
            AssertUploadsSetFor(device, IsBuildTargetMobile());
        }

        [Test]
        public void SwitchReceiverSets_UndoBringsBackTheOtherSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, !IsBuildTargetMobile());
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.SwitchReceiverSets(setup);

            Undo.PerformUndo();

            AssertUploadsSetFor(device, !IsBuildTargetMobile());
        }

        [Test]
        public void SwitchReceiverSets_SkipsADeletedSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var isMobile = IsBuildTargetMobile();
            Platforms.SelectUploadedSet(device, !isMobile);
            Object.DestroyImmediate(isMobile ? device.pc : device.quest);

            var switched = HapticsSetupActions.SwitchReceiverSets(setup);

            var uploaded = isMobile ? device.quest : device.pc;
            Assert.That(switched, Is.EqualTo(1));
            Assert.That(uploaded.activeSelf, Is.True);
            Assert.That(uploaded.tag, Is.EqualTo("Untagged"));
        }

        [Test]
        public void SelectUploadedSets_LeavesOutAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                Platforms.SelectUploadedSet(pasted, false);

                Platforms.SelectUploadedSets(setup, true);

                AssertUploadsSetFor(pasted, false);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void GetProblemsAfterSelecting_TakesTheDevicesAsSelected()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, false);

            Assert.That(UploadChecks.GetProblems(avatar.transform, true).Select(problem => problem.kind),
                Is.EqualTo(new[] { UploadChecks.ProblemKind.WrongSchema }), "The scene uploads the PC set.");
            Assert.That(UploadChecks.GetProblemsAfterSelecting(setup, true), Is.Empty);
        }

        [Test]
        public void GetProblemsAfterSelecting_StillReportsAReceiverOutsideTheDevices()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, false);
            var stray = new GameObject("Stray");
            stray.transform.SetParent(avatar.transform, false);
            stray.AddComponent<VRCContactReceiver>().parameter = "bOSC/v2/Head/0/self";

            var problems = UploadChecks.GetProblemsAfterSelecting(setup, true);

            // The selected Quest set and the stray PC receiver would upload together; the message names the stray.
            Assert.That(problems.Select(problem => problem.kind), Is.EqualTo(new[] { UploadChecks.ProblemKind.Mixed }));
            Assert.That(problems[0].message, Does.Contain("Stray"));
        }

        [Test]
        public void GetProblemsAfterSelecting_CountsTheContactsOfTheSetItWillUpload()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, false);
            AddContacts(device.quest.transform, UploadChecks.QuestContactLimit + 1);

            var problems = UploadChecks.GetProblemsAfterSelecting(setup, true);

            Assert.That(problems.Select(problem => problem.kind), Is.EqualTo(new[] { UploadChecks.ProblemKind.TooManyContacts }));
        }

        [Test]
        public void GetProblemsAfterSelecting_LeavesOutTheContactsOfTheSetItWillDrop()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, false);
            AddContacts(device.pc.transform, UploadChecks.QuestContactLimit + 1);

            Assert.That(UploadChecks.GetProblemsAfterSelecting(setup, true), Is.Empty);
        }

        private static void AddContacts(Transform parent, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var contact = new GameObject($"Contact {i}");
                contact.transform.SetParent(parent, false);
                contact.AddComponent<VRCContactSender>().localOnly = false;
            }
        }

        [Test]
        public void AddDevice_ShowsTheMeshes()
        {
            GiveDefinitionMeshes();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.showMesh, Is.True);
            AssertMeshShown(device.pcMeshObject, true);
            AssertMeshShown(device.questMeshObject, true);
        }

        [Test]
        public void AddDevice_PutsTheMeshesAtTheDeviceRoot()
        {
            GiveDefinitionMeshes();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.pcMeshObject.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(device.questMeshObject.transform.localPosition, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void SetMeshShown_False_HidesTheMeshes()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var changed = HapticsSetupActions.SetMeshShown(setup, definition, false);

            Assert.That(changed, Is.True);
            Assert.That(device.showMesh, Is.False);
            AssertMeshShown(device.pcMeshObject, false);
            AssertMeshShown(device.questMeshObject, false);
        }

        [Test]
        public void SetMeshShown_True_ShowsThemAgain()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetMeshShown(setup, definition, false);

            HapticsSetupActions.SetMeshShown(setup, definition, true);

            Assert.That(device.showMesh, Is.True);
            AssertMeshShown(device.pcMeshObject, true);
            AssertMeshShown(device.questMeshObject, true);
        }

        [Test]
        public void SetMeshShown_UndoBringsBackTheSettingAndTheMeshes()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.SetMeshShown(setup, definition, false);

            Undo.PerformUndo();

            Assert.That(setup.FindDevice(definition).showMesh, Is.True);
            AssertMeshShown(device.pcMeshObject, true);
            AssertMeshShown(device.questMeshObject, true);
        }

        [Test]
        public void SetMeshShown_WorksWithoutMeshes()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var changed = HapticsSetupActions.SetMeshShown(setup, definition, false);

            Assert.That(changed, Is.True);
            Assert.That(device.showMesh, Is.False);
            Assert.That(device.pcMeshObject == null && device.questMeshObject == null, Is.True);
        }

        [Test]
        public void ResetDevice_KeepsHiddenMeshesHidden()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetMeshShown(setup, definition, false);
            var oldMesh = device.pcMeshObject;

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(oldMesh == null, Is.True);
            AssertMeshShown(device.pcMeshObject, false);
            AssertMeshShown(device.questMeshObject, false);
        }

        [Test]
        public void AddDevice_BuildsTheIndicatorInThePcSetFromTheBindposes()
        {
            var model = GiveDefinitionIndicator();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            var modelBones = model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            var bones = device.pcIndicatorObject.GetComponent<SkinnedMeshRenderer>().bones;
            Assert.That(device.pcIndicatorObject.transform.parent, Is.EqualTo(device.pc.transform));
            Assert.That(device.quest.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Empty);
            Assert.That(bones.Select(b => b.name), Is.EqualTo(modelBones.Select(b => b.name)));
            for (var i = 0; i < bones.Length; i++)
            {
                Assert.That(Vector3.Distance(bones[i].localPosition, modelBones[i].localPosition), Is.LessThan(1e-6f), bones[i].name);
                Assert.That(bones[i].parent, Is.EqualTo(device.pcIndicatorObject.transform));
            }

            Assert.That(device.showIndicator, Is.True);
            AssertMeshShown(device.pcIndicatorObject, true);
        }

        [Test]
        public void AddDevice_WithoutAnIndicatorModel_BuildsNone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.pcIndicatorObject == null, Is.True);
            Assert.That(avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Empty);
        }

        [Test]
        public void SetIndicatorShown_False_HidesIt()
        {
            GiveDefinitionIndicator();
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var changed = HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            Assert.That(changed, Is.True);
            Assert.That(device.showIndicator, Is.False);
            AssertMeshShown(device.pcIndicatorObject, false);
        }

        [Test]
        public void SetIndicatorShown_UndoBringsBackTheSettingAndTheIndicator()
        {
            GiveDefinitionIndicator();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            Undo.PerformUndo();

            Assert.That(setup.FindDevice(definition).showIndicator, Is.True);
            AssertMeshShown(device.pcIndicatorObject, true);
        }

        [Test]
        public void ResetDevice_KeepsAHiddenIndicatorHidden()
        {
            GiveDefinitionIndicator();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);
            var oldIndicator = device.pcIndicatorObject;

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(oldIndicator == null, Is.True);
            AssertMeshShown(device.pcIndicatorObject, false);
        }

        [Test]
        public void RemoveSetup_DeletesTheDeviceObjectsAndTheComponent()
        {
            HapticsSetupActions.AddDevice(setup, definition);

            var removed = HapticsSetupActions.RemoveSetup(setup);

            Assert.That(removed, Is.True);
            Assert.That(avatar.GetComponent<HapticsSetup>() == null, Is.True);
            Assert.That(CountDeviceRoots(), Is.EqualTo(0));
            Assert.That(CountReceivers(), Is.EqualTo(0));
        }

        [Test]
        public void RemoveSetup_DeletesASetMovedOutOfTheDevice()
        {
            HapticsSetupActions.AddDevice(setup, definition).quest.transform.SetParent(avatar.transform, false);

            HapticsSetupActions.RemoveSetup(setup);

            Assert.That(CountReceivers(), Is.EqualTo(0));
        }

        [Test]
        public void RemoveSetup_UndoBringsBackTheComponentAndTheDevices()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.RemoveSetup(setup);

            Undo.PerformUndo();

            var restored = avatar.GetComponent<HapticsSetup>();
            Assert.That(restored != null, Is.True);
            Assert.That(restored.FindDevice(definition).deviceRoot != null, Is.True);
            Assert.That(CountReceivers(), Is.EqualTo(6));
        }

        [Test]
        public void RemoveSetup_LeavesAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                HapticsSetupActions.RemoveSetup(setup);

                Assert.That(avatar.GetComponent<HapticsSetup>() == null, Is.True);
                Assert.That(pasted.deviceRoot != null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void RemoveSetup_RefusesAPrefabAsset()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            var asset = PrefabUtility.SaveAsPrefabAsset(avatar, PrefabPath);

            LogAssert.Expect(LogType.Warning, new Regex("Open the prefab"));
            var removed = HapticsSetupActions.RemoveSetup(asset.GetComponent<HapticsSetup>());

            Assert.That(removed, Is.False);
            Assert.That(asset.GetComponent<HapticsSetup>() != null, Is.True);
        }

        [Test]
        public void AddDevice_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            MakePrefabInstance();
            var before = DescribeOverrides();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(GetAddedNames(), Is.EqualTo(new[] { "bHaptics Test" }));
            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.size"));
            Undo.PerformUndo();
            Assert.That(DescribeOverrides(), Is.EqualTo(before));
        }

        [Test]
        public void RemoveDevice_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            var before = DescribeOverrides();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(GetRemovedNames(), Is.EqualTo(new[] { "bHaptics Test" }));
            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.size"));
            Undo.PerformUndo();
            Assert.That(DescribeOverrides(), Is.EqualTo(before));
        }

        [Test]
        public void ResetDevice_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            var before = DescribeOverrides();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(GetRemovedNames(), Is.EqualTo(new[] { "PC", "Quest" }));
            Assert.That(GetAddedNames(), Is.EqualTo(new[] { "PC", "Quest" }));
            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].pc").And.Contain("devices.Array.data[0].quest"));
            Undo.PerformUndo();
            Assert.That(DescribeOverrides(), Is.EqualTo(before));
        }

        [Test]
        public void SwitchReceiverSets_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            Platforms.SelectUploadedSet(device, !IsBuildTargetMobile());
            MakePrefabInstance();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.SwitchReceiverSets(setup);

            Assert.That(GetOverrides(device.pc), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Assert.That(GetOverrides(device.quest), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Undo.PerformUndo();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False);
        }

        [Test]
        public void SetMeshShown_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.SetMeshShown(setup, definition, false);

            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].showMesh"));
            Assert.That(GetOverrides(device.pcMeshObject), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Undo.PerformUndo();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False);
        }

        [Test]
        public void RemoveSetup_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            var before = DescribeOverrides();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.RemoveSetup(setup);

            Assert.That(GetRemovedNames(), Is.EqualTo(new[] { "bHaptics Test" }));
            Assert.That(PrefabUtility.GetRemovedComponents(avatar).Select(c => c.assetComponent).OfType<HapticsSetup>(), Is.Not.Empty);
            Undo.PerformUndo();
            setup = avatar.GetComponent<HapticsSetup>();
            Assert.That(DescribeOverrides(), Is.EqualTo(before));
        }

        [Test]
        public void SetIndicatorShown_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            GiveDefinitionIndicator();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.SetIndicatorShown(setup, definition, false);

            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].showIndicator"));
            Assert.That(GetOverrides(device.pcIndicatorObject), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Undo.PerformUndo();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False);
        }

        /// Two PC nodes and one Quest node, each with a self and an others receiver, and no mesh.
        private static DeviceDefinition CreateDefinition()
        {
            var definition = ScriptableObject.CreateInstance<DeviceDefinition>();
            definition.displayName = "Test";
            definition.productName = "Test Product";
            definition.bone = HumanBodyBones.Head;
            definition.pc = new[] { CreateNode("Node 0", "bOSC/v2/Head/0"), CreateNode("Node 1", "bOSC/v2/Head/1") };
            definition.quest = new[] { CreateNode("Node 0", "bOSC/v2m/Head/0") };
            return definition;
        }

        private static DeviceDefinition.Node CreateNode(string name, string address)
        {
            return new DeviceDefinition.Node
            {
                name = name,
                shape = ContactBase.ShapeType.Sphere,
                radius = 0.05f,
                receivers = new[]
                {
                    new DeviceDefinition.Receiver { address = address + "/self", allowSelf = true, tags = new[] { "Head" } },
                    new DeviceDefinition.Receiver { address = address + "/others", allowOthers = true, tags = new[] { "Hand", "Finger" } },
                },
            };
        }

        /// Count the receivers anywhere under the avatar, active or not: six per device, four PC and two Quest.
        private int CountReceivers()
        {
            return avatar.GetComponentsInChildren<VRCContactReceiver>(true).Length;
        }

        /// Save the avatar as a prefab and connect it, so the objects already on it become parts of a prefab instance.
        /// The definition is saved first: the prefab can't keep a reference to an in-memory one, which would show as an override.
        private void MakePrefabInstance()
        {
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            PrefabUtility.SaveAsPrefabAssetAndConnect(avatar, PrefabPath, InteractionMode.AutomatedAction);
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False, "A fresh prefab instance has no overrides.");
        }

        /// Get the names of the GameObjects added to the instance, sorted.
        private string[] GetAddedNames()
        {
            return PrefabUtility.GetAddedGameObjects(avatar).Select(a => a.instanceGameObject.name).OrderBy(n => n).ToArray();
        }

        /// Get the names of the prefab's GameObjects removed from the instance, sorted.
        private string[] GetRemovedNames()
        {
            return PrefabUtility.GetRemovedGameObjects(avatar).Select(r => r.assetGameObject.name).OrderBy(n => n).ToArray();
        }

        /// Get the property paths of instanceObject that override the prefab, sorted.
        private string[] GetOverrides(Object instanceObject)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(instanceObject);
            return PrefabUtility.GetPropertyModifications(avatar).Where(m => m.target == source).Select(m => m.propertyPath).OrderBy(p => p).ToArray();
        }

        /// The instance's overrides as one line, to compare before an action and after its Undo.
        private string DescribeOverrides()
        {
            return $"added: {string.Join(", ", GetAddedNames())} | removed: {string.Join(", ", GetRemovedNames())} | setup: {string.Join(", ", GetOverrides(setup))}";
        }

        /// Read the build target here rather than through Platforms, so the tests don't check Platforms with itself.
        private static bool IsBuildTargetMobile()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            return target == BuildTarget.Android || target == BuildTarget.iOS;
        }

        /// Assert that device uploads the platform's set, active and untagged, and keeps the other inactive and EditorOnly.
        private static void AssertUploadsSetFor(HapticDevice device, bool isMobile)
        {
            var uploaded = isMobile ? device.quest : device.pc;
            var kept = isMobile ? device.pc : device.quest;
            Assert.That(uploaded.activeSelf, Is.True);
            Assert.That(uploaded.tag, Is.EqualTo("Untagged"));
            Assert.That(kept.activeSelf, Is.False);
            Assert.That(kept.tag, Is.EqualTo("EditorOnly"));
        }

        /// Give the test definition a mesh for each platform: Unity's built-in cube.
        private void GiveDefinitionMeshes()
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            definition.pcMesh = cube;
            definition.questMesh = cube;
        }

        /// Give the test definition the shipped Head indicator model; the builder reads only the model, not the nodes. Returns the model.
        private GameObject GiveDefinitionIndicator()
        {
            const string folder = "Packages/com.bhaptics.vrchat-avatar/Runtime/Meshes/Indicators";
            definition.pcIndicatorModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/HeadIndicator.prefab");
            definition.pcIndicatorMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/IndicatorPlaceholder.mat");
            return definition.pcIndicatorModel;
        }

        /// Add the test device to a second avatar and paste its entry into this setup, as Paste Component As New would. Returns the second avatar.
        private GameObject CreateOtherAvatarWithDevice(out HapticDevice pasted)
        {
            var other = new GameObject("Other Avatar");
            other.AddComponent<VRCAvatarDescriptor>();
            var device = HapticsSetupActions.AddDevice(other.AddComponent<HapticsSetup>(), definition);
            pasted = new HapticDevice
            {
                definition = definition,
                deviceRoot = device.deviceRoot,
                offset = device.offset,
                pc = device.pc,
                quest = device.quest,
            };
            setup.devices.Add(pasted);
            return other;
        }

        /// Assert that mesh is shown, active and untagged, or hidden, inactive and EditorOnly.
        private static void AssertMeshShown(GameObject mesh, bool shown)
        {
            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.activeSelf, Is.EqualTo(shown));
            Assert.That(mesh.tag, Is.EqualTo(shown ? "Untagged" : "EditorOnly"));
        }

        /// Count the scene's device roots for the test definition, active or not.
        private static int CountDeviceRoots()
        {
            return Object.FindObjectsOfType<Transform>(true).Count(t => t.name == "bHaptics Test");
        }
    }
}
