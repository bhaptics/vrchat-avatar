using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace bHaptics.VRChatAvatar
{
    public enum MeshType
    {
        HighPoly,
        LowPoly,
    }

    [Serializable]
    public class HapticDevice
    {
        public DeviceDefinition definition;
        public Transform deviceRoot;
        public Transform offset;
        [FormerlySerializedAs("pc")] public GameObject receiverSet;
        [FormerlySerializedAs("pcMeshObject")] public GameObject meshObject;
        [FormerlySerializedAs("pcIndicatorObject")] public GameObject indicatorObject;
        [FormerlySerializedAs("pcParts")] public List<GameObject> parts = new List<GameObject>();
        public bool showMesh = true;
        public MeshType meshType;
        public bool showIndicator = true;

        // What an earlier version made for Quest. Nothing sets these; Reset clears them.
        public GameObject quest;
        public GameObject questMeshObject;
        public List<GameObject> questParts = new List<GameObject>();
    }
}
