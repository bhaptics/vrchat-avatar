# Changelog

## [3.0.0] - Unreleased

A rewrite of the legacy bHaptics VRChat package (1.x–2.x). It keeps the OSC contract the bHaptics
Player reads, so avatars set up with either work with the Player; set existing avatars up again
to use this version.

### Added

- **bHaptics Setup** component: add, adjust, reset and remove devices from one inspector, with
  every change undoable.
- Devices placed from the avatar's rig: TactVisor, TactSuit Pro and Air, TactSleeve and TactGlove.
- Device models to place devices by eye, with a **Mesh Type** choice of High Poly or Low Poly for
  the vest, and indicators that light up where you're touched, for you and for others.
- The same receivers and indicators on PC and Quest. The Quest Player now reads the PC schema, so
  the smaller Quest set earlier previews made is gone; **Reset** takes it off a device that has
  it.
- **Apply Indicators**, which works on copies of the FX controller and Expression Parameters and
  never edits the originals.
- Upload checks that stop an avatar the Player would misread: Quest (v2m) receivers, the legacy
  package's older receivers (`bOSC_v1_…`, `bHapticsOSC_…`), receivers whose address another tool
  renamed, or more than 16 contacts on Quest.
- **Remove bHaptics from Avatar**, listing what it deletes first.
- Warnings for what the legacy package left on the avatar and in the project.
- With NDMF's Apply on Build on, uploads add the indicators to the avatar being built, so Apply
  Indicators isn't needed and nothing is saved in the project. When the indicators can't be
  added, such as under a Modular Avatar Merge Animator that replaces the FX, the upload leaves
  them out instead of showing them lit. The 256-bit check counts the synced parameters Modular
  Avatar adds, and Modular Avatar's parameter usage counts bHaptics'.
- On an avatar with a VRCFury component, uploads do the same through VRCFury when NDMF doesn't:
  they hand VRCFury the indicators to merge. An avatar with applied indicators stays as it is.
- An Avatar Optimizer asset description that keeps the receivers, and `ParameterExclusions.txt`
  for DexProtect.

### Changed from the legacy package

- Receivers are Local Only: they no longer count toward the performance rank or Quest's contact
  limit, and others see the indicators through synced parameters.
- The current TactSuit and TactSleeve drive two contract nodes with one motor; such a pair is one
  node with both nodes' receivers, so older devices still get every address.
