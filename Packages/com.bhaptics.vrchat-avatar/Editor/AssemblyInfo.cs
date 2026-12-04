using System.Runtime.CompilerServices;

// The AAC writer, the NDMF plugin, the VRCFury callback and the editor tests use the core's internals; the public API is what scripts may rely on.
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Editor.Aac")]
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Editor.Ndmf")]
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Editor.VRCFury")]
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Tests")]
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Tests.Ndmf")]
[assembly: InternalsVisibleTo("com.bhaptics.vrchat-avatar.Tests.VRCFury")]
