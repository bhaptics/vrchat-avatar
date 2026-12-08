using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;

namespace bHaptics.VRChatAvatar
{
    /// Builds a device's scene objects from its definition; records nothing for Undo.
    internal static class DeviceBuilder
    {
        /// Create the device root, Offset, receiver set, mesh and indicator.
        public static HapticDevice CreateDevice(Transform avatarRoot, DeviceDefinition definition)
        {
            var parent = DevicePlacements.GetDeviceRootParent(avatarRoot, definition);
            var axes = DevicePlacements.GetAxes(avatarRoot, definition, parent);
            var origin = DevicePlacements.GetOrigin(avatarRoot, definition, parent);
            var scale = DevicePlacements.GetScale(avatarRoot, definition);

            var deviceRoot = CreateChild($"bHaptics {definition.displayName}", parent);
            deviceRoot.localPosition = Placement.GetDeviceRootPosition(axes, parent, origin, definition.position * scale);
            deviceRoot.localRotation = Placement.GetDeviceRootRotation(axes, parent);
            deviceRoot.localScale = Placement.GetDeviceRootScale(parent) * scale;

            var offset = CreateChild("Offset", deviceRoot);
            offset.gameObject.AddComponent<DeviceOffset>();

            var device = new HapticDevice
            {
                definition = definition,
                deviceRoot = deviceRoot,
                offset = offset,
            };
            CreateReceiverSets(avatarRoot, device);

            AddMeshes(device);
            AddIndicator(device);

            return device;
        }

        /// Create the receiver set under device's Offset, and a glove's fingertip parts under its finger bones.
        /// No Quest set: v2 serves every platform. A device keeps the one an earlier version made until it's reset.
        public static void CreateReceiverSets(Transform avatarRoot, HapticDevice device)
        {
            device.parts.Clear();
            device.questParts.Clear();
            device.receiverSet = CreateReceiverSet("Receivers", avatarRoot, device, device.definition.nodes, device.parts);
            device.quest = null;
            device.questMeshObject = null;
        }

        /// The mesh goes inside the set, so it follows its active state and EditorOnly tag.
        public static void AddMeshes(HapticDevice device)
        {
            device.meshObject = AddMesh(device.receiverSet, device.definition.mesh, device.definition.material);
            ApplyMeshType(device);
            ApplyShowMesh(device);
        }

        /// Put the mesh and material of device's Mesh Type into its mesh object, which stays where it is.
        /// A definition without a low-poly mesh keeps its only one.
        public static void ApplyMeshType(HapticDevice device)
        {
            if (device.meshObject == null)
            {
                return;
            }

            var definition = device.definition;
            var lowPoly = device.meshType == MeshType.LowPoly && definition.lowPolyMesh != null;
            device.meshObject.GetComponent<MeshFilter>().sharedMesh = lowPoly ? definition.lowPolyMesh : definition.mesh;
            device.meshObject.GetComponent<MeshRenderer>().sharedMaterial = lowPoly ? definition.lowPolyMaterial : definition.material;
        }

        /// Hidden meshes are inactive and EditorOnly, so they never upload.
        public static void ApplyShowMesh(HapticDevice device)
        {
            Platforms.SetUploaded(device.meshObject, device.showMesh);
            Platforms.SetUploaded(device.questMeshObject, device.showMesh);
        }

        /// The indicator goes inside the receiver set, for the same reason as the meshes.
        public static void AddIndicator(HapticDevice device)
        {
            device.indicatorObject = CreateIndicator(device.receiverSet, device.definition.indicatorModel, device.definition.indicatorMaterial);
            ApplyShowIndicator(device);
        }

        /// A hidden indicator is inactive and EditorOnly, like a hidden mesh.
        public static void ApplyShowIndicator(HapticDevice device)
        {
            Platforms.SetUploaded(device.indicatorObject, device.showIndicator);
        }

        private static Transform CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        /// Create one receiver set under device's Offset. Returns the set.
        private static GameObject CreateReceiverSet(string name, Transform avatarRoot, HapticDevice device, DeviceDefinition.Node[] nodes, List<GameObject> parts)
        {
            var set = CreateChild(name, device.offset);
            for (var i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                Transform nodeTransform;
                if (DevicePlacements.TryPlaceGloveNode(avatarRoot, device.definition, i, out var bone, out var position))
                {
                    if (bone != null)
                    {
                        // A fingertip node lives under its finger bone so it follows the curl, outside the set.
                        nodeTransform = CreatePart($"bHaptics {device.definition.displayName} {node.name} {name}", bone, parts);
                        nodeTransform.position = position;
                    }
                    else
                    {
                        // Placed in the device's frame, like a definition's node, so a Reset keeps the user's Offset.
                        nodeTransform = CreateChild(node.name, set);
                        nodeTransform.localPosition = device.deviceRoot.InverseTransformPoint(position);
                    }
                }
                else
                {
                    nodeTransform = CreateChild(node.name, set);
                    nodeTransform.localPosition = node.position;
                    nodeTransform.localEulerAngles = node.rotation;
                }

                foreach (var receiver in node.receivers)
                {
                    AddReceiver(nodeTransform.gameObject, node, receiver);
                }
            }

            return set.gameObject;
        }

        /// Create a part under bone, scaled to metres, and add it to parts. Returns its Transform.
        private static Transform CreatePart(string name, Transform bone, List<GameObject> parts)
        {
            var part = CreateChild(name, bone);
            part.localScale = Placement.GetDeviceRootScale(bone);
            parts.Add(part.gameObject);
            return part;
        }

        /// Proximity and Local Only are fixed: the contract needs the first, the contact limits the second.
        private static void AddReceiver(GameObject target, DeviceDefinition.Node node, DeviceDefinition.Receiver spec)
        {
            var receiver = target.AddComponent<VRCContactReceiver>();
            receiver.shapeType = node.shape;
            receiver.radius = node.radius;
            receiver.height = node.height;
            receiver.receiverType = ContactReceiver.ReceiverType.Proximity;
            receiver.localOnly = true;
            receiver.parameter = spec.address;
            receiver.allowSelf = spec.allowSelf;
            receiver.allowOthers = spec.allowOthers;
            receiver.collisionTags = new List<string>(spec.tags);
        }

        /// Add mesh as a child of set at its origin, so a reset mesh reads 0 0 0. Returns null when mesh is empty.
        private static GameObject AddMesh(GameObject set, Mesh mesh, Material material)
        {
            if (mesh == null)
            {
                return null;
            }

            var child = CreateChild("Mesh", set.transform).gameObject;
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = material;
            return child;
        }

        /// Add an Indicator child to set with model's skinned mesh, its bones rebuilt from the bindposes, so the
        /// model's hierarchy doesn't matter. Returns null when model is empty.
        private static GameObject CreateIndicator(GameObject set, GameObject model, Material material)
        {
            if (model == null)
            {
                return null;
            }

            // The bones are objects of their own: a receiver under a bone scaled to 0 would shrink with it.
            var source = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var indicator = CreateChild("Indicator", set.transform);
            var bindposes = source.sharedMesh.bindposes;
            var bones = new Transform[bindposes.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                var pose = bindposes[i].inverse;
                bones[i] = CreateChild(source.bones[i].name, indicator);
                bones[i].localPosition = pose.GetColumn(3);
                bones[i].localRotation = pose.rotation;
                bones[i].localScale = pose.lossyScale;
            }

            var renderer = indicator.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = source.sharedMesh;
            renderer.bones = bones;
            renderer.rootBone = indicator;
            renderer.localBounds = source.sharedMesh.bounds;
            renderer.sharedMaterial = material;
            return indicator.gameObject;
        }
    }
}
