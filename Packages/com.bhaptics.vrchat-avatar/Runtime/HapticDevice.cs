using System;
using System.Collections.Generic;
using UnityEngine;

namespace bHaptics.VRChatAvatar
{
    /// Which of a definition's meshes a device shows; a definition with one mesh shows it either way.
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
        public GameObject pc;
        public GameObject quest;
        public GameObject pcMeshObject;
        public GameObject questMeshObject;
        public GameObject pcIndicatorObject;
        public List<GameObject> pcParts = new List<GameObject>();
        public List<GameObject> questParts = new List<GameObject>();
        public bool showMesh = true;
        public MeshType meshType;
        public bool showIndicator = true;
    }
}
