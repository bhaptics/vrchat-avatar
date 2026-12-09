using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace bHaptics.VRChatAvatar
{
    /// What Apply would change in the avatar's FX and Expression Parameters
    /// for its indicator settings. Empty lists mean nothing to do.
    public class IndicatorPlan
    {
        // Read from the avatar.
        public AnimatorController fx; // the slot's Animator Controller; null with fxUneditable false: Apply creates one
        public VRCExpressionParameters parameters; // the slot's asset; null: Apply copies VRChat's defaults
        public bool fxUneditable; // the slot holds an override controller: the FX is left alone
        public int bitsBefore;

        // What the avatar should hold. The writers work from these.
        public readonly List<IndicatorLayer> layers = new(); // every layer the FX should hold, in order
        public readonly List<string> bools = new(); // every synced Bool the parameters should hold, on both platforms

        // How the FX layers differ. For display and ChangesFx only: a write puts every layer of ours in again.
        public readonly List<string> layersToAdd = new();
        public readonly List<string> layersToReplace = new(); // ours, but reading other parameters or bones
        public readonly List<string> layersToRemove = new();
        public readonly List<string> legacyLayersToRemove = new(); // the legacy package's, always removed

        // How the parameters differ. The writers follow these.
        public readonly List<string> fxParametersToRemove = new();
        // Read by our layers but declared with another type: removed, then declared again.
        public readonly List<string> fxParametersToRetype = new();
        public readonly List<string> boolsToAdd = new();
        // Ours but of another type, unsynced or saved: fixed where they stand, so positions hold.
        public readonly List<string> boolsToFix = new();
        public readonly List<string> boolsToRemove = new();
        // The SDK refuses parameters without a menu, so adding Bools to an avatar without one copies VRChat's default
        // menu. That menu is empty: it replaces VRChat's default emotes.
        public bool copiesDefaultMenu;
        public int bitsAfter;

        public readonly List<string> blockers = new(); // why Apply refuses

        // Layers to write and no Animator As Code to write them with.
        public bool NeedsWriter => layers.Count > 0 && IndicatorApplier.LayerWriter == null;
        public bool ChangesFx => layersToAdd.Count > 0 || layersToReplace.Count > 0 || layersToRemove.Count > 0 || legacyLayersToRemove.Count > 0
            || fxParametersToRemove.Count > 0 || fxParametersToRetype.Count > 0;
        public bool ChangesParameters => boolsToAdd.Count > 0 || boolsToFix.Count > 0 || boolsToRemove.Count > 0;
        public bool IsUpToDate => !ChangesFx && !ChangesParameters;
        // The slots hold nothing of ours or the legacy package's, so a tool that only merges can add all of it.
        public bool StartsClean => layersToAdd.Count == layers.Count && boolsToAdd.Count == bools.Count
            && layersToReplace.Count == 0 && layersToRemove.Count == 0 && legacyLayersToRemove.Count == 0
            && fxParametersToRemove.Count == 0 && fxParametersToRetype.Count == 0 && boolsToFix.Count == 0 && boolsToRemove.Count == 0;
        // Apply writes all our layers again whenever it changes the FX, so those already there lose any edits.
        public int LayersRewritten => ChangesFx ? layers.Count - layersToAdd.Count : 0;
        // An indicator without its current layer keeps the scene's full bone scale, so it uploads lit for everyone.
        public bool LeavesIndicatorsLit => layersToAdd.Count > 0 || layersToReplace.Count > 0 || (fxUneditable && layers.Count > 0);
    }

    /// One indicator's FX layer, as the writer needs it.
    public class IndicatorLayer
    {
        public string name; // the layer and its synced Bool, such as bHaptics/VestFront/12
        public string[] receivers; // the node's receiver parameters
        public Transform bone; // scaled to 0 when off, to scale when on
        public Vector3 scale; // the bone's scale as built from the mesh's bindpose
        public string bonePath; // from the avatar root, as the clips bind it
    }
}
