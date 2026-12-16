using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;

namespace bHaptics.VRChatAvatar
{
    /// What blocks an avatar's bHaptics upload: the inspector shows these and the build
    /// callback stops the build on them. Only avatars that upload a bHaptics receiver
    /// are checked, so the package never blocks an avatar that doesn't use it.
    public static class UploadChecks
    {
        /// Quest strips every contact on an avatar with more than this many that aren't Local Only (contract item 6).
        internal const int QuestContactLimit = 16;

        public enum ProblemKind
        {
            QuestSchema, // v2m receivers: discontinued, so an avatar carrying them is set up again before it uploads
            LegacySchema, // bOSC_v1_ and bHapticsOSC_ receivers, which only the legacy package made
            TooManyContacts,
            Renamed, // shows in the build, after other tools ran
        }

        // A contract address with more around it was renamed by another
        // tool: Modular Avatar appends $<hash>, VRCFury prefixes VF_<n>_.
        private static readonly Regex Address = new Regex($@"{Contract.Prefix}v2m?/({Contract.Segments})/\d+/(self|others)");

        public class Problem
        {
            public ProblemKind kind;
            public string message;
        }

        /// Get what blocks uploading avatarRoot for the platform;
        /// empty when nothing does or no bHaptics receiver uploads.
        public static List<Problem> GetProblems(Transform avatarRoot, bool isMobile)
        {
            var problems = new List<Problem>();
            var uploaded = avatarRoot.GetComponentsInChildren<VRCContactReceiver>(true)
                .Where(receiver => receiver.parameter != null && IsUploaded(receiver, avatarRoot))
                .ToList();
            var renamed = uploaded.Where(receiver => IsRenamed(receiver.parameter)).ToList();
            var haptic = uploaded.Where(receiver => receiver.parameter.StartsWith(Contract.Prefix) && !renamed.Contains(receiver)).ToList();
            var legacy = uploaded.Where(receiver => Contract.LegacyPrefixes.Any(receiver.parameter.StartsWith)).ToList();
            if (haptic.Count == 0 && renamed.Count == 0 && legacy.Count == 0)
            {
                return problems;
            }

            if (renamed.Count > 0)
            {
                problems.Add(Create(ProblemKind.Renamed,
                    $"Another tool, such as Modular Avatar or VRCFury, renamed {renamed.Count} receivers' bHaptics parameters, so the bHaptics Player can't read them: "
                    + $"{Describe(renamed.Select(receiver => receiver.parameter))}. Leave bOSC/ parameters out of that tool's renaming."));
            }

            // On every platform, new uploads and updates alike: v2 serves them all, and v2 with v2m confuses the Players.
            var quest = haptic.Where(receiver => receiver.parameter.StartsWith(Contract.V2m)).ToList();
            if (quest.Count > 0)
            {
                problems.Add(Create(ProblemKind.QuestSchema,
                    $"Quest (v2m) receivers would upload, and every platform uses the PC (v2) ones now: {Describe(quest.Select(receiver => receiver.name))}. "
                    + "Reset a device in bHaptics Setup to remove its own. Delete the ones the legacy package added, and add those devices in bHaptics Setup."));
            }

            if (legacy.Count > 0)
            {
                problems.Add(Create(ProblemKind.LegacySchema,
                    $"Receivers from the legacy bHaptics package would upload: {Describe(legacy.Select(receiver => receiver.name))}. "
                    + "If you can, remove everything bHaptics from this avatar, then add the devices again in bHaptics Setup."));
            }

            if (isMobile)
            {
                // VRChat counts inactive contacts too, since an animation can turn them on.
                var contacts = avatarRoot.GetComponentsInChildren<ContactBase>(true).Count(contact => !contact.localOnly && !IsEditorOnly(contact, avatarRoot));
                if (contacts > QuestContactLimit)
                {
                    problems.Add(Create(ProblemKind.TooManyContacts,
                        $"{contacts} contacts aren't Local Only, inactive ones included. With more than {QuestContactLimit}, Quest removes every contact on the avatar, bHaptics' too. Make some Local Only or remove them."));
                }
            }

            return problems;
        }

        /// Returns true when target uploads: active in the hierarchy,
        /// with no EditorOnly tag on it or above it up to avatarRoot.
        internal static bool IsUploaded(Component target, Transform avatarRoot)
        {
            return target.gameObject.activeInHierarchy && !IsEditorOnly(target, avatarRoot);
        }

        internal static bool IsEditorOnly(Component target, Transform avatarRoot)
        {
            for (var current = target.transform; current != null; current = current.parent)
            {
                if (current.CompareTag(Platforms.EditorOnly))
                {
                    return true;
                }

                if (current == avatarRoot)
                {
                    break;
                }
            }

            return false;
        }

        private static Problem Create(ProblemKind kind, string message)
        {
            return new Problem { kind = kind, message = message };
        }

        private static bool IsRenamed(string parameter)
        {
            var match = Address.Match(parameter);
            return match.Success && match.Value != parameter;
        }

        /// Name up to three of names and count the rest.
        private static string Describe(IEnumerable<string> names)
        {
            var distinct = names.Distinct().ToList();
            var shown = string.Join(", ", distinct.Take(3));
            return distinct.Count > 3 ? $"{shown} and {distinct.Count - 3} more" : shown;
        }
    }
}
