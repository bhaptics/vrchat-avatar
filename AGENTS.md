# bHaptics VRChat Avatar Package v3

Guidance for AI coding agents (and humans) working in this repository.

## Overview
bHaptics Avatar (`com.bhaptics.vrchat-avatar`) is a VPM package that adds bHaptics haptic devices
to VRChat avatars: it places contact receivers on the avatar, and the bHaptics Player turns their
values into vibration. This repository holds **v3**, a **full rewrite** of the v2 package
([bhaptics/VRChatOSC](https://github.com/bhaptics/VRChatOSC)), not a refactor. v3 owes v2 nothing
but the OSC contract below. It is in early development.

## Repository layout
- `Packages/com.bhaptics.vrchat-avatar/` — the package, and the only thing that ships. Edit here:
  `Runtime/` and `Editor/`.
- `Contract/` — the contract reference, outside the package so it doesn't ship.
- `Assets/` — local scratch, mostly untracked (test avatars are licensed). Dev-only content (test
  scenes, dev tools) goes in `Assets/_/`, apart from the package. `.gitignore` tracks only the
  paths it lists; add a `!` line to track more. `Assets/_/Tests/` is tracked: the editor tests,
  kept out of the package so they don't ship. `UserSettings/` is not tracked.
- `.github/workflows/release.yml` — builds the release zip and .unitypackage, from
  `vrchat-community/template-package`; reads the package name from the `PACKAGE_NAME`
  repository variable. The VPM listing is built in `bhaptics/vpm` from this repository's releases.

## Development setup
- Unity 2022.3.22f1; manage packages with VCC or ALCOM.
- Depends on VRChat SDK - Avatars (`com.vrchat.avatars` `>=3.10.0`).
- Animator generation uses **Animator As Code 1.x**, not the legacy `V1-2022-04` tag v2 uses.
  The bHaptics listing (`https://vpm.bhaptics.com/index.json`) carries AAC core and its VRChat
  extension, so VCC installs them with ours; developers of this repository can take AAC from
  that listing or from hai-vr's (`https://hai-vr.github.io/vpm-listing/index.json`). An install
  that skips VCC (the `.unitypackage`) can lack AAC, so code that uses AAC lives in its own editor
  assembly, `com.bhaptics.vrchat-avatar.Editor.Aac`, that compiles only when AAC is installed
  (`versionDefines`); the inspector keeps working without it, warns, and guides the user to the
  bHaptics listing. That assembly only writes layers: on load it sets
  `IndicatorApplier.LayerWriter`, and the core plans, copies and removes without AAC.
  `package.json` lists AAC core and its VRChat extension.
- NDMF is optional, and `package.json` doesn't list it. Its plugin lives in its own editor
  assembly, `com.bhaptics.vrchat-avatar.Editor.Ndmf`, and its tests in
  `com.bhaptics.vrchat-avatar.Tests.Ndmf`; both compile only with NDMF `>=1.15.0 <2.0.0-a`
  installed (`versionDefines`; Unity orders prereleases as semver, so `-a` keeps 2.0 betas out).
  On load the plugin sets `Platforms.NdmfBuilds` to whether NDMF runs: Apply on Build at
  upload, Apply on Play in Play Mode.
- VRCFury is optional, and `package.json` doesn't list it. Its build callback lives in its own
  editor assembly, `com.bhaptics.vrchat-avatar.Editor.VRCFury`, and its tests in
  `com.bhaptics.vrchat-avatar.Tests.VRCFury`; both compile only with VRCFury `>=1.1529.0 <2.0.0`
  installed (`versionDefines`; measured with 1.1529 and 1.1551). It uses VRCFury's public API
  (`com.vrcfury.api`) and nothing else: VRCFury's own types are internal, so its components are
  found by type name. On load it sets `Platforms.VRCFuryBuilds`.
- Call out any change to `package.json`, `Packages/vpm-manifest.json` or `Packages/manifest.json`;
  it changes what gets installed.

## Conventions
- Package ID `com.bhaptics.vrchat-avatar`, display name "bHaptics Avatar", version `3.0.0-preview.N`
  during development.
- Assemblies follow Package Maker's naming: `com.bhaptics.vrchat-avatar` (Runtime),
  `com.bhaptics.vrchat-avatar.Editor` (editor-only), and `com.bhaptics.vrchat-avatar.Tests`
  (editor tests, in `Assets/_/Tests/`). The asmdef, not the folder name, decides editor vs
  runtime: editor code and UXML/USS go under `Editor/`; an `Editor` folder inside `Runtime/` is
  not editor-only.
- Namespace `bHaptics.VRChatAvatar` for every package assembly, `.Tests` for the tests. Never end
  a namespace in `.Editor` — it shadows `UnityEditor.Editor` inside it.
- No `b` prefix on class names (v2 had one). Do not pick names that shadow Unity types:
  `Animator`, `Avatar`, `Shader`, `GUI`, `EditorGUI`, `DeviceType`. Never pattern-replace `b[A-Z]`
  when porting: `bHaptics…` and the `bOSC/` parameter prefix also match.
- Generated assets (FX copies etc.) go to `Assets/bHaptics/Generated/` in the user's project:
  never into the package folder, which VCC replaces wholesale on update, nor next to the source,
  which may sit in `Packages/` or a vendor folder. Name them
  `<source>@bHaptics_yyyyMMdd-HHmmss.<ext>` (`Avatar_FX@bHaptics_20261110-120446.controller`), a
  new name every time, with `GenerateUniqueAssetPath` as the same-second guard. When the source is
  already one of our copies, replace its `@bHaptics_…` suffix instead of adding a second one. Keep
  `.meta` GUIDs stable across versions.
- Inside the FX, layer names start with `bHaptics/`. Parameters are the contract addresses, plus
  the synced indicator Bools `bHaptics/<Device>/<n>`, which stay out of `bOSC/`. Create AAC clips
  with `NewClip(name)`, which names them `zAutogenerated/<AssetKey>__<name>_<n>`, so they can be
  told apart (`NewClip()` puts a GUID there). A copied FX still holds the previous Apply's
  embedded clips, so Apply removes ours before adding new ones.
- The package ships `ParameterExclusions.txt` for DexProtect, a third-party avatar encryption
  tool: every contract address, both `bOSC/v2/…` and `bOSC/v2m/…`, whatever the avatar carries;
  v2m stays for avatars already uploaded with it. No code reads it.
- Code, comments, docs and commit messages are in English. Comments are one or two lines: the
  constraint or the gotcha.

## The OSC contract (version 2)
The bHaptics Player is the consumer: it reads the avatar's parameters over VRChat's OSC. The
contract below must not change; everything else (classes, UI, prefabs, FX layers, indicator look,
receiver count and shape) is free to change.

Package version and contract version are separate. Package v3 keeps the **v2 contract** — the
`v2`/`v2m` in the addresses below is the contract version. Do not change the contract from this
repository; any change gets its own contract version (v2.1 and so on), agreed with the Player side.

The contract holds two schemas, v2 and v2m. v2m is the smaller one made for Quest, whose Player
once read nothing else. Both Players read v2 now, so this package writes v2 on every platform and
creates no v2m receivers. v2m stays in the contract: the Players keep playing avatars already
uploaded with it, and the package blocks an upload that would carry it, so such an avatar is set
up again before it uploads.

1. **Addresses:** `bOSC/v2/<Device>/<n>/self|others`; `bOSC/v2m/...` in the v2m schema. Device
   segments: `Head`, `VestFront`, `VestBack`, `ForearmL/R`, `HandL/R`, `GloveL/R`, `FootL/R`.
   Receiver parameters reach the Player without any animator declaration.
2. **One schema per avatar, enforced:** never put v2 and v2m on the same avatar; the Players
   misbehave (the Quest Player plays nothing, the PC Player doubles the vibration). The Players
   pick the schema by parameter path prefix, so keep the `bOSC/` subtree for haptic channels only,
   and never give a parameter the `bOSC_v1_` or `bHapticsOSC_` prefix (older schemas).
3. **Values:** Float 0..1; the Player vibrates that hard. Receivers must be **Proximity**.
4. **self/others:** separate so the Player can give different effects for your own touch and
   another's. Exception in v2m: the Quest vest has 10 receivers that accept both and write only
   `/others`.
5. **Node → body region** as in the v2.3.0 prefabs. Their positions are defaults: users may move
   receivers, so the contract fixes what each node means, not where it sits. Head is **4 nodes**
   (0–3); the PC Player interpolates for discontinued six-motor headsets.
6. **Quest:** at most 16 contacts that are not Local Only on the whole avatar, or VRChat strips
   every contact. **v2m** (existing avatars only): representative nodes (vest front
   0,3,8,10,11,18 and back 2,9,16,19; head 0; arm 0); arms and hands share `HandL/HandR`; no
   feet; Quest gloves use Local Only receivers.
7. Animator parameters are internal (v2 declared them Bool only to drive the indicator).

The reference is `Contract/v2.3.0-contract.json` (+ `.md` summary): 220 receivers extracted from the package v2.3.0 prefabs, mesh-less variants
only. "v2.3.0" in that name is the package it came from, not a contract version.

## Architecture
A direction to build in small vertical slices, not a fixed design: one setup component on the
avatar (editor-only, `IEditorOnly`) holds the device list → device definitions as data → a planner
computes what to build without touching the scene → emitters write receivers, parameters and
indicator layers into a controller they are given → a destructive apply. A scripting API comes
first and the inspector (UI Toolkit) sits on top. This package stays free of Modular Avatar
dependencies and works without NDMF.

Scene changes (adding, removing or resetting a device, choosing its mesh) take effect at
once and are recorded for Undo. Apply is only for the FX and Expression Parameters changes that
indicators need; with NDMF's Apply on Build on, or on an avatar VRCFury builds, the build makes
them instead (see Indicators and VRCFury builds), and the inspector offers no Apply.

Rules any design has to keep:
- **References, not names.** Hold assets and scene objects by reference (object fields,
  ScriptableObjects), never by name or path: users rename, move and duplicate them. What no
  reference can hold is found by name: our FX layers by the `bHaptics/` prefix, our clips by the
  `zAutogenerated/<AssetKey>__` prefix, parameters by name. Layers are not assets, and each FX
  copy gets new sub-assets, so references into an earlier copy go stale. Animation bindings are
  paths: compute them from the referenced objects, and rebuild them when those objects move.
- **Never edit the user's originals.** Content changes go to copies: FX layers to a copy of the
  controller in the avatar's FX slot, synced parameters to a copy of its Expression Parameters.
  Those slots are the only sources we look at; an avatar with no FX gets a new controller.
  Before Apply, say which asset is copied, what changes, and the copy's name and folder, and warn
  about everything Apply deletes, such as our layers the user has edited. Record every write for
  Undo; asset creation is not undoable, so Undo after Apply leaves the copy file behind.
- **FX is reconciled, not recorded.** Settings come only from the component. The inspector
  compares the FX in the slot with what those settings need (our layers present, their content,
  their bindings, conflicts) and lists the changes. There is no apply record or version stamp.
- **Core apart from UI.** Every inspector action must be reproducible from a script, so an agent
  can run it through an editor eval. No modal dialogs in the core API (a scripted call would
  hang); confirmations belong to the UI, and plans such as the FX change list come back as data.
- **Where data lives.** What is edited live (device roots etc.) is referenced from the setup
  component; fixed package files of one kind in large numbers (meshes etc.) are catalogued in
  ScriptableObjects.
- **Prevent broken avatars.** The package is responsible for keeping v2m receivers and the
  older schemas' receivers (`bOSC_v1_`, `bHapticsOSC_`) out of uploads, on every platform, and the
  Quest contact count within its limit (contract items 2 and 6), and blocks the upload when a
  check fails. It also blocks receivers whose address
  another tool renamed in the build (Modular Avatar appends `$<hash>`, VRCFury prefixes
  `VF_<n>_`), since the Players read only the contract addresses. Checks count only receivers that are active and not EditorOnly. The
  Quest contact count also counts inactive contacts, as VRChat does.
  Avatar Optimizer's Trace and Optimize deletes receivers whose parameters nothing declares, and
  its built-in bHaptics entry lacks v2m, so the package ships an AAO Asset Description (an asset,
  not a code dependency) marking `bOSC/.*` as read by external tools. Only these checks block
  the upload; every other problem is a warning.
- **Receivers are Local Only.** Every receiver we create is Local Only: only the wearer's client
  sends OSC to the Player, Local Only contacts count toward neither the performance rank nor
  Quest's 16, and others see indicators through synced parameters instead.
- **Device placement.** A device is `<bone>/bHaptics <Device>` (the device root) `/Offset`
  `/Receivers` (its receiver set) `/` the receiver nodes, mesh and indicator. The device root's
  scale is normalised to metres (a Vest's is then
  scaled by the avatar's torso, hips to neck, against 0.43 m, fitted by eye a little under a real
  adult's 0.45 m) and its rotation is set
  once at creation from the avatar root's axes and bone positions, never from bone axes, in the
  avatar's scene pose at that moment (not the imported rest pose). Its position, also set at
  creation, is the definition's offset in the device's axes and metres (scaled with the device)
  from the bone, from the avatar's View Position for Head (root position and rotation, not scale),
  for a Vest from the bone raised to the shoulder joints, or for a Forearm from the middle of the
  forearm, halfway from the elbow to the wrist. The receivers and mesh
  share that frame; the mesh sits at its origin, so a reset mesh reads 0 0 0, and the receiver
  nodes carry their own positions. Each device kind's rules (bone, axes,
  origin, scale, fallbacks) are code in one place; definitions hold the numbers and nodes.
  Head and Vest use the avatar's axes; Forearm, Hand, Glove and Foot take theirs from bone
  positions.
  The Offset is the user's adjustment and the only transform the inspector edits. No constraints:
  a glove's fingertip nodes sit under the finger bones, as parts outside the device root (on the
  hand, with a warning, when fingers are not mapped). A non-Humanoid rig
  gets its devices at the avatar root, with a warning. A PhysBone that moves a device is never
  edited; reporting it isn't built.
- **Platforms.** Every platform uploads the same thing: one receiver set per device, v2, with
  its indicators. The build target decides only the Quest contact limit. Every material uses a
  `VRChat/Mobile` shader, since it uploads to Quest too. A device's mesh is the user's choice
  (Mesh Type: High Poly or Low Poly, where the definition has both), never the platform's; a new
  device starts on High Poly. Hand and Foot are discontinued and left out of the catalog, so Add
  Device doesn't offer them, but their definitions stay. Devices set up by an earlier preview may
  still carry a Quest (v2m) set: the upload check blocks one that would upload, Reset deletes it,
  and no build fixes it on its own.
- **Node layout.** Nodes follow the current products, which drive two contract nodes with one
  motor: the vest's rows 3 and 4 (12+16, 13+17, 14+18, 15+19, front and back) and the forearm's
  0+3, 1+4, 2+5. Each pair is one node holding both nodes' receivers, so older hardware still gets
  every address. A vest pair sits where row 4 was, and rows 1 and 2 are spaced evenly between
  row 0 and it; a forearm pair is a capsule covering both old spheres.
- **Indicators.** Optional per device (on when a device is added) and always shown to others. The
  wearer's FX turns the receivers' values into a synced Bool `bHaptics/<Device>/<n>` per
  indicator, and every client's FX shows the indicator from that Bool. VRChat matches synced
  parameters across PC and Quest by position and type, not by name, so the Bools keep the same
  positions on both builds. One layer
  with a small FSM per indicator (no Direct Blend Tree); the look is a bone-scale skinned mesh.
  Indicators show on every platform. Head, Vest and Forearm have indicator models, with one
  indicator per node (head 4, vest 32, each forearm 3, so 42 bits at most); gloves, hands and
  feet have none. A merged node's indicator
  ORs all its receivers.
  When the avatar's synced parameters would pass 256
  bits, Apply refuses and asks the user to turn indicators off.
  With NDMF's Apply on Build on, the build does Apply's work on the avatar being built, for the
  setup on the avatar root only. It plans in FirstChance, while the FX is still the one the
  inspector sees (NDMF empties a committed FX when it reopens it, and Modular Avatar commits in
  Resolving), and writes in Generating, before Modular Avatar merges its animators: our layers
  into NDMF's FX again every build (AAC writes them into a controller in memory, and NDMF clones
  them in) and the Bools into a copy of the Expression Parameters in memory, so nothing is saved
  in the project. NDMF's `RemoveLayer` misses the layers it cloned from the slot; use
  `RemoveLayers`. Where Apply would refuse, the build leaves the indicators out rather than upload
  them lit, but still takes our and legacy layers out of the FX, and still declares the Bools when
  only the layers can't be written. An MA Merge Animator that replaces the FX would drop our
  layers after we write them, so the planner finds one by type name (no MA dependency) and blocks.
  With Apply on Build on, the 256-bit check also counts the synced parameters NDMF plugins such
  as MA report through NDMF's parameter introspection; VRCFury's go unseen, and the README says
  so. Our Bools are reported there too, for MA's parameter usage; MA reads that list in the build
  only to rename parameters.
- **VRCFury builds.** When NDMF doesn't run and VRCFury builds the avatar (a VRCFury component
  that isn't EditorOnly, the setup on the descriptor's object, and nothing of ours or the legacy
  package's in the FX or Expression Parameters slots), an `IVRCSDKPreprocessAvatarCallback` at
  -20000, before NDMF
  (-11000) and VRCFury (-10000), does the build's work: it adds a VRCFury
  Full Controller holding our layers and Bools as assets in memory, with `bOSC/*` and `bHaptics/*`
  as global parameters so VRCFury doesn't rename them. VRCFury merges it and nothing is saved in
  the project. Where Apply would refuse, it leaves the indicators out as the NDMF build does. An
  avatar with applied indicators stays on Apply. `Platforms.GetBuildTool` names the tool that
  does the build's work, and the inspector's texts follow it. VRCFury and NDMF run the build
  callbacks on entering Play Mode too, so exactly one of the two paths must engage there.
- **Inspector.** UI Toolkit, with the layout in UXML/USS; code only shows, hides and fills it.
  Unity draws the component header and its ⋮ menu: we can only append items
  (`[MenuItem("CONTEXT/HapticsSetup/…")]`), and the ? icon comes from `[HelpURL]`. UI text is
  English only and uses bHaptics' official product names. UI and user docs call the v1–v2
  packages "legacy", since "v2" also names the contract. The full design is a local mock under
  `Assets/_/` (untracked); the package inspector takes over its pieces slice by slice, each only
  once it works.
- **Write Defaults:** no WD tool here; the VRChat SDK builder already warns about mixed WD and
  WD-off empty clips. Layers we add follow the WD of the controller they go into and use no empty
  clips, so they never trigger those warnings themselves.

Lessons from v2 not to repeat: logic trapped in the inspector, state inferred from the scene, FX
copies deleted and recreated (breaks avatars sharing an FX file), editor writes to prefab
instances not recorded as overrides, silent failures (unmapped bone, mixed platforms).

## Contributing
- `main` holds the last release and `develop` the work toward the next one. Do not commit straight
  to either: branch from `develop` and open the PR against it (GitHub offers `main` by default).
- To release, merge `develop` into `main` by PR, then run Build Release on `main`. An urgent fix to a
  release branches from `main`, and is merged into `develop` as well.
- Merge every PR with a merge commit, never a squash, so the per-intent commits survive and the two
  branches share their history.
- Split commits by intent, each revertible on its own.

## References
- v2 package: https://github.com/bhaptics/VRChatOSC
- User guide: https://bhaptics.notion.site/How-to-play-VRChat-with-bHaptics-1226d5724b8b80229ab9e0001ab70b61
