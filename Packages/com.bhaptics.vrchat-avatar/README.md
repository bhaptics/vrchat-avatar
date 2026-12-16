# bHaptics Avatar

Adds bHaptics haptic devices to VRChat avatars. Contact receivers on the avatar report where it's
touched, and the bHaptics Player plays that on your devices.

Full guide: [How to play VRChat with bHaptics](https://bhaptics.notion.site/How-to-play-VRChat-with-bHaptics-1226d5724b8b80229ab9e0001ab70b61)

## Requirements

- Unity 2022.3 and VRChat SDK - Avatars 3.10.0 or later
- Animator As Code V1 - VRChat, for indicators. VCC installs it with bHaptics Avatar.
- The bHaptics Player, running while you play
- Optional: NDMF 1.15 or later, which Modular Avatar installs, or VRCFury. With NDMF's **Apply on
  Build** on, as it is by default, or on an avatar that uses VRCFury, uploads add the indicators
  for you.

## Install

Add the bHaptics listing to VCC or ALCOM (`https://vpm.bhaptics.com/index.json`), then add
**bHaptics Avatar** to your avatar project.

## Quick start

1. Add **bHaptics Setup** to your avatar root, the object with the VRC Avatar Descriptor.
2. Click **Add Device** and pick your devices.
3. Open each device's row and adjust its **Offset** so the device sits where you wear it. **Show
   Mesh** shows the device model to help; for the vest, **Mesh Type** picks its High Poly or
   Low Poly model.
4. Click **Apply Indicators** so the spots you're touched on light up, for you and for others.
   With NDMF or VRCFury, skip this: the upload adds them.
5. Upload as usual.

Every change can be undone with Ctrl+Z.

## PC and Quest

Every platform uses the same receivers and indicators, so one setup serves your PC and Quest
uploads. Update the bHaptics Player on your Quest to the latest version; older ones don't read
these avatars.

On Quest, VRChat allows at most 16 contacts that aren't Local Only. bHaptics' receivers are Local
Only and don't count, and bHaptics blocks the upload when the avatar's other contacts pass 16.

VRChat matches synced parameters between the PC and Quest builds by position. Whenever you turn
an indicator on or off, upload both builds again so they stay in step.

### Avatars set up with an earlier 3.0 preview

Earlier previews gave each device a second, smaller set of receivers for Quest. They aren't used
any more, and an avatar that would upload them is blocked. Click **Reset** on that device in
bHaptics Setup: it rebuilds the device's receivers from the defaults and keeps its Offset.

## With Modular Avatar or VRCFury

bHaptics Avatar works alongside both. The bHaptics Player reads only the original parameter
names, so keep them out of these tools' renaming; bHaptics blocks the upload if a receiver was
renamed.

- Modular Avatar: in an MA Parameters component above the devices, don't remap or auto-rename
  `bOSC/` and `bHaptics/` parameters.
- VRCFury: if a device sits under a Full Controller, add `bOSC/*` and `bHaptics/*` to its Global
  Parameters.

An avatar uses VRCFury when it has at least one VRCFury component somewhere under its root, such
as a prefab you added that carries one. Having VRCFury installed in the project isn't enough: an
avatar with no VRCFury component is one VRCFury doesn't build, so it uses **Apply Indicators**.
The inspector names the tool that does the work in the upload.

On an avatar that uses VRCFury, uploads hand the indicators to VRCFury, which merges them as it
builds the avatar; with NDMF's Apply on Build on, NDMF adds them instead. An avatar you
already clicked **Apply Indicators** on keeps its applied indicators. To move it over, put its
original FX controller and Expression Parameters back in the VRC Avatar Descriptor.

Avatar Optimizer's Trace and Optimize keeps the receivers: the package ships the description it
needs.

## Moving from the legacy package

Avatars set up with the legacy package (1.x–2.x) need to be set up again. The inspector lists
what the legacy package left behind. If you can, remove everything bHaptics from the avatar and
set it up again; otherwise delete all of what is listed, or bHaptics may malfunction. Delete the
receivers **Select Receivers** picks and the `Assets/bHapticsOSC` folder, then click **Apply
Indicators** to take the legacy layers out of the FX; with NDMF, uploads leave them out. If the
legacy guide had you import Animator As Code into `Assets`, delete that folder too unless another
tool uses it.

An avatar is blocked from uploading while it carries the legacy package's Quest receivers or its
older ones (`bOSC_v1_…` or `bHapticsOSC_…` parameters), until they are deleted and the devices are
added again in bHaptics Setup.

## What Apply Indicators changes

Apply never edits your FX controller or Expression Parameters. It copies them into
`Assets/bHaptics/Generated/`, changes the copies and points the avatar at them. Each indicator
takes one synced parameter bit; Apply refuses to take the avatar past VRChat's 256.

An avatar without an Expressions Menu of its own gets an empty one, since the VRChat SDK won't
upload Expression Parameters without a menu. It replaces VRChat's default emotes.

With NDMF or VRCFury there's nothing to apply: each upload writes the indicators into the avatar
it builds and saves nothing in your project. When something keeps it from that, such as going
past 256 bits, the upload goes ahead without the indicators and the inspector says why.

## Removing

Use **Remove bHaptics from Avatar…** at the bottom of the inspector or in the component's ⋮ menu.
It lists what it will delete before it does anything.

## Known limitations

- Gloves have no indicators.
- Device models and indicators count toward the performance rank, and Quest's limits are low.
  Each model shown is a mesh and a material slot; each device's indicators are a skinned mesh, a
  material slot and a bone per indicator. A head, a vest and both arms with their models shown
  make the avatar Very Poor on Quest by themselves, and so do their indicators. Receivers cost
  nothing, so turn **Show Mesh** or **Show Indicator** off where the rank matters.
- Device models and indicators use VRChat's Standard Lite shader on PC too, since the same
  materials upload to Quest. They take no shadows and only the main directional light lights them
  per pixel, so they look a little plainer than with Unity's Standard shader.
- An Animator Override Controller in the FX slot isn't supported: Apply asks for an Animator
  Controller there.
- A Modular Avatar Merge Animator that replaces the FX (Replace mode) would drop the indicators'
  layers with it, so uploads leave the indicators out and the inspector says why. Vibration still
  works. Set the Merge Animator to Append to keep them.
- The 256 synced parameter bits bHaptics checks include the ones Modular Avatar adds during the
  upload, with NDMF's Apply on Build on, but never VRCFury's. If VRCFury's take the avatar past
  256, VRCFury compresses the parameters your menu controls, which then sync more slowly, and
  fails the upload only when that isn't enough. Turn **Show Indicator** off for a device to free
  its bits.
- On an avatar without a Humanoid rig, devices are placed at the avatar root.
