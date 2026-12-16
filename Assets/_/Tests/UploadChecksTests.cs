using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;

namespace bHaptics.VRChatAvatar.Tests
{
    public class UploadChecksTests
    {
        private GameObject avatar;

        [SetUp]
        public void SetUp()
        {
            avatar = new GameObject("Avatar");
            avatar.AddComponent<VRCAvatarDescriptor>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(avatar);
        }

        [Test]
        public void AnAvatarWithoutHapticReceivers_IsNeverBlocked()
        {
            AddSenders(UploadChecks.QuestContactLimit + 1);

            Assert.That(UploadChecks.GetProblems(avatar.transform, true), Is.Empty);
        }

        [Test]
        public void V2Receivers_BlockNeitherUpload()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);

            Assert.That(GetKinds(true), Is.Empty);
            Assert.That(GetKinds(false), Is.Empty);
        }

        [Test]
        public void QuestReceivers_BlockEitherUpload()
        {
            AddReceiver("bOSC/v2m/Head/0/self", avatar.transform);

            Assert.That(GetKinds(false), Is.EqualTo(new[] { UploadChecks.ProblemKind.QuestSchema }));
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.QuestSchema }));
        }

        [Test]
        public void BothSchemas_BlockEitherUpload()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            AddReceiver("bOSC/v2m/Head/0/self", avatar.transform);

            Assert.That(GetKinds(false), Is.EqualTo(new[] { UploadChecks.ProblemKind.QuestSchema }));
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.QuestSchema }));
        }

        [TestCase("bOSC_v1_Head_0")]
        [TestCase("bHapticsOSC_Head_0")]
        public void LegacyReceivers_BlockEitherUpload(string parameter)
        {
            AddReceiver(parameter, avatar.transform);

            Assert.That(GetKinds(false), Is.EqualTo(new[] { UploadChecks.ProblemKind.LegacySchema }));
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.LegacySchema }));
        }

        [Test]
        public void LegacyReceiversNextToV2_BlockEitherUpload()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            AddReceiver("bOSC_v1_Head_0", avatar.transform);

            Assert.That(GetKinds(false), Is.EqualTo(new[] { UploadChecks.ProblemKind.LegacySchema }));
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.LegacySchema }));
        }

        [Test]
        public void InactiveAndEditorOnlyReceivers_DontCount()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            var editorOnly = new GameObject("Quest");
            editorOnly.transform.SetParent(avatar.transform, false);
            editorOnly.tag = "EditorOnly";
            AddReceiver("bOSC/v2m/Head/0/self", editorOnly.transform);
            AddReceiver("bOSC_v1_Head_0", editorOnly.transform);
            AddReceiver("bOSC/v2m/Head/1/self", avatar.transform).gameObject.SetActive(false);
            AddReceiver("bHapticsOSC_Head_1", avatar.transform).gameObject.SetActive(false);

            Assert.That(GetKinds(false), Is.Empty);
        }

        [Test]
        public void ContactsThatArentLocalOnly_BlockAQuestUploadPastTheLimit()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            AddSenders(UploadChecks.QuestContactLimit);
            Assert.That(GetKinds(true), Is.Empty);

            AddSenders(1);
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.TooManyContacts }));
        }

        [Test]
        public void AddressesAnotherToolRenamed_Block()
        {
            // As Modular Avatar and VRCFury rename them.
            AddReceiver("bOSC/v2/Head/0/self$0123456789ab", avatar.transform);
            AddReceiver("VF_12_bOSC/v2/Head/1/self", avatar.transform);

            Assert.That(GetKinds(false), Is.EqualTo(new[] { UploadChecks.ProblemKind.Renamed }));
        }

        [Test]
        public void InactiveContacts_CountTowardTheQuestLimit_EditorOnlyOnesDont()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            AddSenders(UploadChecks.QuestContactLimit);
            AddSenders(1)[0].tag = "EditorOnly";
            Assert.That(GetKinds(true), Is.Empty);

            AddSenders(1)[0].SetActive(false);
            Assert.That(GetKinds(true), Is.EqualTo(new[] { UploadChecks.ProblemKind.TooManyContacts }));
        }

        [Test]
        public void TheCallback_StopsABlockedBuild()
        {
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            AddReceiver("bOSC/v2m/Head/0/self", avatar.transform);

            LogAssert.Expect(LogType.Error, new Regex(@"\[bHaptics\] Upload blocked: Quest \(v2m\) receivers would upload"));
            Assert.That(new UploadCheckCallback().OnPreprocessAvatar(avatar), Is.False);
        }

        [Test]
        public void TheCallback_StopsABuildWithLegacyReceivers()
        {
            AddReceiver("bOSC_v1_Head_0", avatar.transform);

            LogAssert.Expect(LogType.Error, new Regex(@"\[bHaptics\] Upload blocked: Receivers from the legacy bHaptics package would upload"));
            Assert.That(new UploadCheckCallback().OnPreprocessAvatar(avatar), Is.False);
        }

        [Test]
        public void TheCallback_LetsAnAvatarWithoutHapticReceiversThrough()
        {
            AddSenders(UploadChecks.QuestContactLimit + 1);

            Assert.That(new UploadCheckCallback().OnPreprocessAvatar(avatar), Is.True);
        }

        [Test]
        public void ParametersOnlyTheFxDeclares_BlockNeitherUpload()
        {
            // The Players play receivers; a v2m parameter left in the FX alone reaches neither.
            AddReceiver("bOSC/v2/Head/0/self", avatar.transform);
            var fx = GiveFxDeclaring("bOSC/v2m/Head/0/self");

            try
            {
                Assert.That(GetKinds(false), Is.Empty);
                Assert.That(GetKinds(true), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(fx);
            }
        }

        private UploadChecks.ProblemKind[] GetKinds(bool isMobile)
        {
            return UploadChecks.GetProblems(avatar.transform, isMobile).Select(problem => problem.kind).ToArray();
        }

        /// Add a Local Only receiver writing parameter, as the package builds them, under parent.
        private static VRCContactReceiver AddReceiver(string parameter, Transform parent)
        {
            var node = new GameObject(parameter.Replace('/', ' '));
            node.transform.SetParent(parent, false);
            var receiver = node.AddComponent<VRCContactReceiver>();
            receiver.parameter = parameter;
            receiver.localOnly = true;
            return receiver;
        }

        /// Put an in-memory FX declaring a Float parameter into the descriptor's FX slot. Returns it, for the test to destroy.
        private AnimatorController GiveFxDeclaring(string parameter)
        {
            var fx = new AnimatorController();
            fx.AddParameter(parameter, AnimatorControllerParameterType.Float);
            var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx } };
            return fx;
        }

        /// Add count senders that aren't Local Only, like an avatar's own contacts. Returns their objects.
        private GameObject[] AddSenders(int count)
        {
            var senders = new GameObject[count];
            for (var i = 0; i < count; i++)
            {
                senders[i] = new GameObject($"Sender {i}");
                senders[i].transform.SetParent(avatar.transform, false);
                senders[i].AddComponent<VRCContactSender>().localOnly = false;
            }

            return senders;
        }
    }
}
