using System;
using UnityEngine;
using VRC.Dynamics;

namespace bHaptics.VRChatAvatar
{
    public class DeviceDefinition : ScriptableObject
    {
        public string displayName;  // e.g. Head
        public string productName;  // e.g. TactVisor
        public DeviceKind kind;
        public HumanBodyBones bone;
        public Vector3 position;
        public Node[] nodes;
        public Mesh mesh;
        public Material material;
        public GameObject indicatorModel;
        public Material indicatorMaterial;
        public Mesh lowPolyMesh;
        public Material lowPolyMaterial;

        [Serializable]
        public class Node
        {
            public string name;
            public Vector3 position;
            public Vector3 rotation;
            public ContactBase.ShapeType shape;
            public float radius;
            public float height; // capsule only
            public Receiver[] receivers;
        }

        [Serializable]
        public class Receiver
        {
            public string address; // e.g. bOSC/v2/Head/0/self
            public bool allowSelf;
            public bool allowOthers;
            public string[] tags;
        }
    }
}
