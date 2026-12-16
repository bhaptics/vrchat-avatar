using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Validation;

namespace bHaptics.VRChatAvatar.Tests
{
    /// Rules every shipped definition keeps, whatever the contract JSON says: the schema, self/others against the receiver flags, the merged node pairs, and the indicators.
    public class DefinitionTests
    {
        private const string Folder = "Packages/com.bhaptics.vrchat-avatar/Runtime/Definitions";

        [Test]
        public void EveryReceiverUsesTheV2Schema()
        {
            foreach (var definition in LoadDefinitions())
            {
                foreach (var receiver in definition.nodes.SelectMany(node => node.receivers))
                {
                    Assert.That(receiver.address, Does.StartWith("bOSC/v2/"), definition.name);
                }
            }
        }

        [Test]
        public void SelfAndOthersMatchTheReceiverFlags()
        {
            foreach (var definition in LoadDefinitions())
            {
                foreach (var receiver in definition.nodes.SelectMany(node => node.receivers))
                {
                    if (receiver.address.EndsWith("/self"))
                    {
                        Assert.That(receiver.allowSelf && !receiver.allowOthers, Is.True, receiver.address);
                        continue;
                    }

                    Assert.That(receiver.address, Does.EndWith("/others"));
                    Assert.That(receiver.allowOthers && !receiver.allowSelf, Is.True, receiver.address);
                }
            }
        }

        // Node n and n + count share one motor on current products, so they share one node.
        [TestCase("Vest", "VestFront", 12, 4, 32)]
        [TestCase("Vest", "VestBack", 12, 4, 32)]
        [TestCase("ForearmL", "ForearmL", 0, 3, 3)]
        [TestCase("ForearmR", "ForearmR", 0, 3, 3)]
        public void MergedPairsShareANode(string definitionName, string segment, int first, int count, int nodeCount)
        {
            var definition = AssetDatabase.LoadAssetAtPath<DeviceDefinition>($"{Folder}/{definitionName}.asset");

            Assert.That(definition.nodes.Length, Is.EqualTo(nodeCount));
            for (var n = first; n < first + count; n++)
            {
                var addresses = new[] { n, n + count }.SelectMany(i => new[] { $"bOSC/v2/{segment}/{i}/others", $"bOSC/v2/{segment}/{i}/self" });
                var node = definition.nodes.Single(candidate => candidate.receivers.Any(receiver => receiver.address == $"bOSC/v2/{segment}/{n}/self"));
                Assert.That(node.receivers.Select(receiver => receiver.address), Is.EquivalentTo(addresses), node.name);
            }
        }

        [Test]
        public void IndicatorModelsHaveABonePerNode()
        {
            var withIndicators = LoadDefinitions().Where(d => d.indicatorModel != null).ToArray();

            // Gloves, hands and feet have no indicator model.
            Assert.That(withIndicators.Select(d => d.name), Is.EquivalentTo(new[] { "Head", "Vest", "ForearmL", "ForearmR" }));
            foreach (var definition in withIndicators)
            {
                var renderers = definition.indicatorModel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(1), definition.name);
                Assert.That(renderers[0].sharedMesh.bindposes.Length, Is.EqualTo(renderers[0].bones.Length), definition.name);
                Assert.That(renderers[0].bones.Select(bone => bone.name), Is.EquivalentTo(definition.nodes.Select(Indicators.GetBoneName)), definition.name);
                Assert.That(definition.indicatorMaterial, Is.Not.Null, definition.name);
            }
        }

        // The same materials upload to Quest, where the SDK panel's shader check also reads inactive and EditorOnly renderers.
        [Test]
        public void EveryMaterialPassesTheQuestShaderCheck()
        {
            var root = new GameObject("Avatar");
            try
            {
                var materials = LoadDefinitions().SelectMany(d => new[] { d.material, d.lowPolyMaterial, d.indicatorMaterial });
                foreach (var material in materials.Where(m => m != null).Distinct())
                {
                    var child = new GameObject(material.name);
                    child.transform.SetParent(root.transform);
                    child.AddComponent<MeshRenderer>().sharedMaterial = material;
                }

                var illegal = ValidationUtils.FindIllegalShaders(root, AvatarValidation.ShaderWhiteList);

                Assert.That(illegal.Select(shader => shader.name), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void IndicatorParametersAreUniqueAndOutsideBosc()
        {
            var names = LoadDefinitions().Where(d => d.indicatorModel != null).SelectMany(d => d.nodes).Select(Indicators.GetParameterName).ToArray();

            Assert.That(names, Is.Unique);
            Assert.That(names, Has.All.StartWith("bHaptics/"));
        }

        [Test]
        public void TheCatalogListsEveryOfferedDefinitionOnce()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<DeviceCatalog>($"{Folder}/Catalog.asset");
            // Hand and Foot are discontinued and left out of Add Device; their definitions stay.
            var offered = LoadDefinitions().Where(d => d.kind != DeviceKind.Hand && d.kind != DeviceKind.Foot);

            Assert.That(catalog.definitions, Is.Unique);
            Assert.That(catalog.definitions, Is.EquivalentTo(offered));
        }

        private static DeviceDefinition[] LoadDefinitions()
        {
            return AssetDatabase.FindAssets("t:DeviceDefinition", new[] { Folder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<DeviceDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
        }
    }
}
