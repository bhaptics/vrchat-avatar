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
            Assert.That(device.receiverSet.transform.parent, Is.EqualTo(device.offset));
            Assert.That(device.receiverSet.GetComponentsInChildren<VRCContactReceiver>(true).Length, Is.EqualTo(4));
            Assert.That(device.quest == null, Is.True, "v2 serves every platform, so there's no Quest set.");
            Assert.That(CountReceivers(), Is.EqualTo(4));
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

            var receivers = device.receiverSet.GetComponentsInChildren<VRCContactReceiver>(true);
            var specs = definition.nodes.SelectMany(node => node.receivers).ToArray();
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
        public void AddDevice_UploadsThePcSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.receiverSet.activeSelf, Is.True);
            Assert.That(device.receiverSet.tag, Is.EqualTo("Untagged"));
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
            var movedSet = device.receiverSet;
            movedSet.transform.SetParent(avatar.transform, false);

            HapticsSetupActions.RemoveDevice(setup, definition);

            Assert.That(movedSet == null, Is.True);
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
                var oldSet = pasted.receiverSet;

                LogAssert.Expect(LogType.Warning, new Regex("on another avatar"));
                var reset = HapticsSetupActions.ResetDevice(setup, definition);

                Assert.That(reset, Is.False);
                Assert.That(oldSet != null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void HasQuestLeftovers_LeavesOutAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                SelectQuestSet(pasted);

                Assert.That(Platforms.HasQuestLeftovers(setup), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void ResetDevice_ReplacesTheSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var oldSet = device.receiverSet;

            var reset = HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(reset, Is.True);
            Assert.That(oldSet == null, Is.True);
            Assert.That(device.receiverSet.transform.parent, Is.EqualTo(device.offset));
            Assert.That(CountReceivers(), Is.EqualTo(4));
        }

        [Test]
        public void ResetDevice_TakesOutAQuestSetFromAnEarlierVersion()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            var oldQuest = device.quest;

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(oldQuest == null && device.quest == null, Is.True);
            Assert.That(Platforms.HasQuestLeftovers(device), Is.False);
            Assert.That(CountReceivers(), Is.EqualTo(4));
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
            var movedSet = device.receiverSet;
            movedSet.transform.SetParent(avatar.transform, false);

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(movedSet == null, Is.True);
            Assert.That(CountReceivers(), Is.EqualTo(4));
        }

        [Test]
        public void ResetDevice_KeepsAGlovesHandNodesOnTheOffset()
        {
            // Without a Humanoid rig every glove node stays on the hand, which is the avatar root here.
            definition.kind = DeviceKind.Glove;
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var before = device.receiverSet.transform.GetChild(0).position;
            device.offset.localPosition = new Vector3(0f, 0.1f, 0f);

            HapticsSetupActions.ResetDevice(setup, definition);

            var expected = before + (device.offset.position - device.deviceRoot.position);
            Assert.That(Vector3.Distance(device.receiverSet.transform.GetChild(0).position, expected), Is.LessThan(0.0001f));
        }

        [Test]
        public void ResetDevice_UndoBringsBackTheOldSets()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var setId = device.receiverSet.GetInstanceID();
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.ResetDevice(setup, definition);

            Undo.PerformUndo();

            var restored = setup.FindDevice(definition);
            Assert.That(restored.receiverSet.GetInstanceID(), Is.EqualTo(setId));
            Assert.That(CountReceivers(), Is.EqualTo(4));
        }

        [Test]
        public void ResetDevice_RedoBringsBackTheNewSets()
        {
            HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.ResetDevice(setup, definition);
            var device = setup.FindDevice(definition);
            var setId = device.receiverSet.GetInstanceID();

            Undo.PerformUndo();
            Undo.PerformRedo();

            var redone = setup.FindDevice(definition);
            Assert.That(redone.receiverSet != null && redone.receiverSet.GetInstanceID() == setId, Is.True);
            Assert.That(redone.receiverSet.transform.parent, Is.EqualTo(redone.offset));
            Assert.That(CountReceivers(), Is.EqualTo(4));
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
        public void RemoveQuestSets_DeletesTheQuestSetAndUploadsThePcSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            var oldQuest = device.quest;
            var receiverSet = device.receiverSet;
            Assert.That(UploadChecks.GetProblems(avatar.transform, false).Select(problem => problem.kind),
                Is.EqualTo(new[] { UploadChecks.ProblemKind.QuestSchema }), "The scene uploads the Quest set.");

            var removed = HapticsSetupActions.RemoveQuestSets(setup);

            Assert.That(removed, Is.EqualTo(1));
            Assert.That(oldQuest == null && device.quest == null, Is.True);
            Assert.That(device.receiverSet, Is.EqualTo(receiverSet), "The receiver set stays, with the user's edits.");
            Assert.That(device.receiverSet.activeSelf, Is.True);
            Assert.That(device.receiverSet.tag, Is.EqualTo("Untagged"));
            Assert.That(Platforms.HasQuestLeftovers(setup), Is.False);
            Assert.That(CountReceivers(), Is.EqualTo(4));
            Assert.That(UploadChecks.GetProblems(avatar.transform, false), Is.Empty);
        }

        [Test]
        public void RemoveQuestSets_DeletesAQuestSetThatDoesntUpload()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            Platforms.SetUploaded(device.receiverSet, true);
            Platforms.SetUploaded(device.quest, false);
            Assert.That(Platforms.UploadsQuestSet(setup), Is.False);

            var removed = HapticsSetupActions.RemoveQuestSets(setup);

            Assert.That(removed, Is.EqualTo(1));
            Assert.That(device.quest == null, Is.True);
            Assert.That(CountReceivers(), Is.EqualTo(4));
        }

        [Test]
        public void RemoveQuestSets_LeavesOtherDevicesAlone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var receiverSet = device.receiverSet;

            var removed = HapticsSetupActions.RemoveQuestSets(setup);

            Assert.That(removed, Is.EqualTo(0));
            Assert.That(device.receiverSet, Is.EqualTo(receiverSet));
        }

        [Test]
        public void RemoveQuestSets_UndoBringsBackTheQuestSet()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            var questId = device.quest.GetInstanceID();
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.RemoveQuestSets(setup);

            Undo.PerformUndo();

            var restored = setup.FindDevice(definition);
            Assert.That(restored.quest != null && restored.quest.GetInstanceID() == questId, Is.True);
            AssertUploadsQuestSet(restored);
        }

        [Test]
        public void RemoveQuestSets_TurnsOnAPcSetWhoseQuestSetIsGone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            Object.DestroyImmediate(device.quest);

            var removed = HapticsSetupActions.RemoveQuestSets(setup);

            Assert.That(removed, Is.EqualTo(1));
            Assert.That(device.receiverSet.activeSelf, Is.True);
            Assert.That(device.receiverSet.tag, Is.EqualTo("Untagged"));
        }

        [Test]
        public void RemoveQuestSets_LeavesOutAnotherAvatarsObjects()
        {
            var other = CreateOtherAvatarWithDevice(out var pasted);
            try
            {
                SelectQuestSet(pasted);

                var removed = HapticsSetupActions.RemoveQuestSets(setup);

                Assert.That(removed, Is.EqualTo(0));
                AssertUploadsQuestSet(pasted);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void AddDevice_ShowsTheMeshes()
        {
            GiveDefinitionMeshes();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.showMesh, Is.True);
            AssertMeshShown(device.meshObject, true);
        }

        [Test]
        public void AddDevice_PutsTheMeshesAtTheDeviceRoot()
        {
            GiveDefinitionMeshes();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.meshObject.transform.localPosition, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void SetMeshShown_False_HidesTheMeshes()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var changed = HapticsSetupActions.SetMeshShown(setup, definition, false);

            Assert.That(changed, Is.True);
            Assert.That(device.showMesh, Is.False);
            AssertMeshShown(device.meshObject, false);
        }

        [Test]
        public void SetMeshShown_True_ShowsThemAgain()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetMeshShown(setup, definition, false);

            HapticsSetupActions.SetMeshShown(setup, definition, true);

            Assert.That(device.showMesh, Is.True);
            AssertMeshShown(device.meshObject, true);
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
            AssertMeshShown(device.meshObject, true);
        }

        [Test]
        public void AddDevice_ShowsTheHighPolyMesh()
        {
            GiveDefinitionMeshes();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.meshType, Is.EqualTo(MeshType.HighPoly));
            AssertMesh(device, definition.mesh, definition.material);
        }

        [Test]
        public void SetMeshType_SwapsTheMeshInTheSameObject()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            var meshObject = device.meshObject;

            var set = HapticsSetupActions.SetMeshType(setup, definition, MeshType.LowPoly);

            Assert.That(set, Is.True);
            Assert.That(device.meshObject, Is.EqualTo(meshObject));
            AssertMesh(device, definition.lowPolyMesh, definition.lowPolyMaterial);

            HapticsSetupActions.SetMeshType(setup, definition, MeshType.HighPoly);

            AssertMesh(device, definition.mesh, definition.material);
        }

        [Test]
        public void SetMeshType_UndoBringsBackTheSettingAndTheMesh()
        {
            GiveDefinitionMeshes();
            HapticsSetupActions.AddDevice(setup, definition);
            Undo.IncrementCurrentGroup();
            HapticsSetupActions.SetMeshType(setup, definition, MeshType.LowPoly);

            Undo.PerformUndo();

            var restored = setup.FindDevice(definition);
            Assert.That(restored.meshType, Is.EqualTo(MeshType.HighPoly));
            AssertMesh(restored, definition.mesh, definition.material);
        }

        [Test]
        public void SetMeshType_RefusesADefinitionWithOneMesh()
        {
            GiveDefinitionMeshes();
            definition.lowPolyMesh = null;
            var device = HapticsSetupActions.AddDevice(setup, definition);

            LogAssert.Expect(LogType.Warning, new Regex("has only one mesh"));
            var set = HapticsSetupActions.SetMeshType(setup, definition, MeshType.LowPoly);

            Assert.That(set, Is.False);
            Assert.That(device.meshType, Is.EqualTo(MeshType.HighPoly));
        }

        [Test]
        public void ResetDevice_KeepsTheMeshType()
        {
            GiveDefinitionMeshes();
            HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetMeshType(setup, definition, MeshType.LowPoly);

            HapticsSetupActions.ResetDevice(setup, definition);

            var device = setup.FindDevice(definition);
            Assert.That(device.meshType, Is.EqualTo(MeshType.LowPoly));
            AssertMesh(device, definition.lowPolyMesh, definition.lowPolyMaterial);
        }

        [Test]
        public void SetMeshShown_WorksWithoutMeshes()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            var changed = HapticsSetupActions.SetMeshShown(setup, definition, false);

            Assert.That(changed, Is.True);
            Assert.That(device.showMesh, Is.False);
            Assert.That(device.meshObject == null && device.questMeshObject == null, Is.True);
        }

        [Test]
        public void ResetDevice_KeepsHiddenMeshesHidden()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetMeshShown(setup, definition, false);
            var oldMesh = device.meshObject;

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(oldMesh == null, Is.True);
            AssertMeshShown(device.meshObject, false);
        }

        [Test]
        public void AddDevice_BuildsTheIndicatorInThePcSetFromTheBindposes()
        {
            var model = GiveDefinitionIndicator();

            var device = HapticsSetupActions.AddDevice(setup, definition);

            var modelBones = model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            var bones = device.indicatorObject.GetComponent<SkinnedMeshRenderer>().bones;
            Assert.That(device.indicatorObject.transform.parent, Is.EqualTo(device.receiverSet.transform));
            Assert.That(bones.Select(b => b.name), Is.EqualTo(modelBones.Select(b => b.name)));
            for (var i = 0; i < bones.Length; i++)
            {
                Assert.That(Vector3.Distance(bones[i].localPosition, modelBones[i].localPosition), Is.LessThan(1e-6f), bones[i].name);
                Assert.That(bones[i].parent, Is.EqualTo(device.indicatorObject.transform));
            }

            Assert.That(device.showIndicator, Is.True);
            AssertMeshShown(device.indicatorObject, true);
        }

        [Test]
        public void AddDevice_WithoutAnIndicatorModel_BuildsNone()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);

            Assert.That(device.indicatorObject == null, Is.True);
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
            AssertMeshShown(device.indicatorObject, false);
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
            AssertMeshShown(device.indicatorObject, true);
        }

        [Test]
        public void ResetDevice_KeepsAHiddenIndicatorHidden()
        {
            GiveDefinitionIndicator();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            HapticsSetupActions.SetIndicatorShown(setup, definition, false);
            var oldIndicator = device.indicatorObject;

            HapticsSetupActions.ResetDevice(setup, definition);

            Assert.That(oldIndicator == null, Is.True);
            AssertMeshShown(device.indicatorObject, false);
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
            HapticsSetupActions.AddDevice(setup, definition).receiverSet.transform.SetParent(avatar.transform, false);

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
            Assert.That(CountReceivers(), Is.EqualTo(4));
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

            Assert.That(GetRemovedNames(), Is.EqualTo(new[] { "Receivers" }));
            Assert.That(GetAddedNames(), Is.EqualTo(new[] { "Receivers" }));
            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].receiverSet"));
            Undo.PerformUndo();
            Assert.That(DescribeOverrides(), Is.EqualTo(before));
        }

        [Test]
        public void RemoveQuestSets_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            var device = HapticsSetupActions.AddDevice(setup, definition);
            SelectQuestSet(device);
            MakePrefabInstance();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.RemoveQuestSets(setup);

            Assert.That(GetRemovedNames(), Is.EqualTo(new[] { "Quest" }));
            Assert.That(GetOverrides(device.receiverSet), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].quest"));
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
            Assert.That(GetOverrides(device.meshObject), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Undo.PerformUndo();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False);
        }

        [Test]
        public void SetMeshType_OnAPrefabInstance_RecordsOverridesThatUndoReverts()
        {
            GiveDefinitionMeshes();
            var device = HapticsSetupActions.AddDevice(setup, definition);
            MakePrefabInstance();
            Undo.IncrementCurrentGroup();

            HapticsSetupActions.SetMeshType(setup, definition, MeshType.LowPoly);

            Assert.That(GetOverrides(setup), Does.Contain("devices.Array.data[0].meshType"));
            Assert.That(GetOverrides(device.meshObject.GetComponent<MeshFilter>()), Is.EqualTo(new[] { "m_Mesh" }));
            Assert.That(GetOverrides(device.meshObject.GetComponent<MeshRenderer>()), Is.EqualTo(new[] { "m_Materials.Array.data[0]" }));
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
            Assert.That(GetOverrides(device.indicatorObject), Is.EqualTo(new[] { "m_IsActive", "m_TagString" }));
            Undo.PerformUndo();
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(avatar, false), Is.False);
        }

        /// Two nodes, each with a self and an others receiver, and no mesh.
        private static DeviceDefinition CreateDefinition()
        {
            var definition = ScriptableObject.CreateInstance<DeviceDefinition>();
            definition.displayName = "Test";
            definition.productName = "Test Product";
            definition.bone = HumanBodyBones.Head;
            definition.nodes = new[] { CreateNode("Node 0", "bOSC/v2/Head/0"), CreateNode("Node 1", "bOSC/v2/Head/1") };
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

        /// Count the receivers anywhere under the avatar, active or not: four per device.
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

        /// Give device a Quest set as an earlier version made it, if it has none, and make it the one that uploads.
        private static void SelectQuestSet(HapticDevice device)
        {
            if (device.quest == null)
            {
                device.quest = new GameObject("Quest");
                device.quest.transform.SetParent(device.offset, false);
                var node = new GameObject("Node 0");
                node.transform.SetParent(device.quest.transform, false);
                node.AddComponent<VRCContactReceiver>().parameter = "bOSC/v2m/Head/0/self";
            }

            Platforms.SetUploaded(device.receiverSet, false);
            Platforms.SetUploaded(device.quest, true);
            device.parts.ForEach(part => Platforms.SetUploaded(part, false));
            device.questParts.ForEach(part => Platforms.SetUploaded(part, true));
        }

        /// Assert that device uploads its Quest set, active and untagged, and keeps the receiver set inactive and EditorOnly.
        private static void AssertUploadsQuestSet(HapticDevice device)
        {
            Assert.That(device.quest.activeSelf, Is.True);
            Assert.That(device.quest.tag, Is.EqualTo("Untagged"));
            Assert.That(device.receiverSet.activeSelf, Is.False);
            Assert.That(device.receiverSet.tag, Is.EqualTo("EditorOnly"));
        }

        /// Give the test definition its meshes, Unity's built-in cube and, as the low-poly one, its quad,
        /// each with the shipped material of that kind.
        private void GiveDefinitionMeshes()
        {
            const string folder = "Packages/com.bhaptics.vrchat-avatar/Runtime/Meshes/TactSuitPro";
            definition.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            definition.material = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/PC/TSP_Atlas_PC.mat");
            definition.lowPolyMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            definition.lowPolyMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/Quest/TSP_Atlas_Quest.mat");
        }

        /// Assert that device's mesh object shows mesh with material.
        private static void AssertMesh(HapticDevice device, Mesh mesh, Material material)
        {
            Assert.That(mesh, Is.Not.Null);
            Assert.That(device.meshObject.GetComponent<MeshFilter>().sharedMesh, Is.EqualTo(mesh));
            Assert.That(device.meshObject.GetComponent<MeshRenderer>().sharedMaterial, Is.EqualTo(material));
        }

        /// Give the test definition the shipped Head indicator model; the builder reads only the model, not the nodes. Returns the model.
        private GameObject GiveDefinitionIndicator()
        {
            const string folder = "Packages/com.bhaptics.vrchat-avatar/Runtime/Meshes/Indicators";
            definition.indicatorModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/HeadIndicator.prefab");
            definition.indicatorMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/IndicatorPlaceholder.mat");
            return definition.indicatorModel;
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
                receiverSet = device.receiverSet,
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
