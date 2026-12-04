# Changelog

## [3.0.0] - Unreleased

A rewrite of the legacy bHaptics VRChat package (1.x–2.x). It keeps the OSC contract the bHaptics
Player reads, so avatars set up with either work with the Player; set existing avatars up again
to use this version.

### Added

- **bHaptics Setup** component: add, adjust, reset and remove devices from one inspector, with
  every change undoable.
- Devices placed from the avatar's rig: TactVisor, TactSuit Pro and Air, TactSleeve and TactGlove.
- Device models to place devices by eye, and indicators that light up where you're touched, for
  you and for others (PC).
- PC and Quest receivers on every device, and **Switch Receivers Now** to match the build target.
- **Apply Indicators**, which works on copies of the FX controller and Expression Parameters and
  never edits the originals.
- Upload checks that stop an avatar the Player would misread: PC and Quest receivers together,
  the other platform's parameters in the FX, receivers whose address another tool renamed, or
  more than 16 contacts on Quest.
- **Remove bHaptics from Avatar**, listing what it deletes first.
- Warnings for what the legacy package left on the avatar and in the project.
- With NDMF's Apply on Build on, uploads switch each device's receivers to the build target and
  add the indicators to the avatar being built, so Switch Receivers Now and Apply Indicators aren't
  needed and nothing is saved in the project. When the indicators can't be added, such as under a
  Modular Avatar Merge Animator that replaces the FX, the upload leaves them out instead of
  showing them lit. The 256-bit check counts the synced parameters Modular Avatar adds, and
  Modular Avatar's parameter usage counts bHaptics'.
- On an avatar with a VRCFury component, uploads do the same through VRCFury when NDMF doesn't:
  they switch the receivers and hand VRCFury the indicators to merge. An avatar with applied
  indicators stays as it is.
- An Avatar Optimizer asset description that keeps the receivers, and `ParameterExclusions.txt`
  for DexProtect.

### Changed from the legacy package

- Receivers are Local Only: they no longer count toward the performance rank or Quest's contact
  limit, and others see the indicators through synced parameters.
- The current TactSuit and TactSleeve drive two contract nodes with one motor; such a pair is one
  node with both nodes' receivers, so older devices still get every address.
