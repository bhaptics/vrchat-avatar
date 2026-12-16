using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace bHaptics.VRChatAvatar
{
    /// Walks a layer's state machine: sub-state machines and nested blend trees are included, and a broken layer's
    /// missing machines, states and motions are left out. What Apply deletes and keeps both come from here.
    internal static class AnimatorGraph
    {
        /// Get machine and every state machine under it.
        internal static IEnumerable<AnimatorStateMachine> GetMachines(AnimatorStateMachine machine)
        {
            if (machine == null)
            {
                return Enumerable.Empty<AnimatorStateMachine>();
            }

            return machine.stateMachines.SelectMany(child => GetMachines(child.stateMachine)).Prepend(machine);
        }

        /// Get every state of machine and of the state machines under it.
        internal static IEnumerable<AnimatorState> GetStates(AnimatorStateMachine machine)
        {
            return GetMachines(machine).SelectMany(m => m.states).Select(s => s.state).Where(s => s != null);
        }

        /// Get every motion machine plays, inside blend trees and sub-state machines too.
        internal static IEnumerable<Motion> GetMotions(AnimatorStateMachine machine)
        {
            return GetStates(machine).SelectMany(s => Expand(s.motion));
        }

        /// Get motion and, when it's a blend tree, every motion under it.
        internal static IEnumerable<Motion> Expand(Motion motion)
        {
            if (motion == null)
            {
                return Enumerable.Empty<Motion>();
            }

            var tree = motion as BlendTree;
            if (tree == null)
            {
                return new[] { motion };
            }

            return tree.children.SelectMany(c => Expand(c.motion)).Prepend(motion);
        }
    }
}
