# Reality Strike — AR Laser Tag Implementation Plan

**Edition:** Offline Wi-Fi multiplayer MVP • Android + iOS  
**Status:** Engineering specification for Codex or another local coding agent; not a finished Unity project  
**Owner:** Hitesh Suthar  
**Updated:** 16 December 2026  
**Working title:** Reality Strike (provisional; check availability before release)

## 1. Mission and scope

Build an original mobile augmented-reality laser-tag game. Each player sees the live rear-camera view on their own phone, with a fictional animated blaster, health, energy ammunition, reload, score, a match timer and AR items on the floor. Friends create or join the same private room over local Wi-Fi, including a supported phone hotspot. Gameplay must function without an internet connection after installation and any one-time AR provider setup.

The game is an opt-in, private-venue experience. Use clearly marked game tokens and virtual targets, never recognition or tracking of arbitrary people. Game health and elimination are entirely virtual. Keep physical movement slow and in a designated safe area; no roads, stairs, real weapons, or uninvolved people. The MVP uses stylized energy equipment, not military weapon replicas. Camera processing stays on-device; no camera video transmission, facial recognition, body recognition, or recording.

### MVP priorities (in order)

1. Install and launch a genuine Android Unity app; then verify on iOS.
2. Display rear-camera AR tracking and an original placeholder blaster.
3. Have a complete offline training loop (virtual targets, energy, reload, score and health).
4. Create a private room on the local network; join with a host address.
5. Add nearby room discovery, room code and manual connection fallback.
6. Synchronize player readiness, game state, score, health, ammo and match timer.
7. Register consenting game tokens and calibrate a shared AR space.
8. Place and collect synchronized virtual loot.
9. Finish a match, show results, rematch and cleanly exit.
10. Test real Android/iOS pairs, without internet, under different Wi-Fi conditions.

**Not now:** advertisements, AdMob SDK, IAP, cosmetics economy, subscriptions, Firebase, login, analytics, remote matchmaking, Photon, Relay, Cloud Anchors, voice chat, external cloud databases or dedicated servers. Keep these out of the package manifest and scope until Hitesh explicitly approves a later phase. Virtual grenade-style energy effects and multiple equipment models are also deferred until core play is stable.

## 2. Technology decisions

| Component | MVP choice | Why |
|---|---|---|
| Engine | A supported Unity 6 LTS version | Android/iOS build pipeline, AR, 3D, mobile rendering and profiling |
| Programming | C# | All menus and gameplay in one codebase |
| Render pipeline | URP, mobile-quality settings | Suitable for lightweight virtual objects over camera |
| AR | AR Foundation + ARCore XR Plugin + ARKit XR Plugin | Common AR abstractions for both platforms |
| Multiplayer | Unity Netcode for GameObjects (NGO) + Unity Transport (UTP) | Direct LAN host/client connectivity; no required Photon cloud account |
| Discovery | Manual IPv4 address first; native Bonjour/Android NSD later | Reliable fallback and convenient room listing |
| UI | Unity Canvas / uGUI, TextMeshPro, Input System | Straightforward HUD, touch targets and safe areas |
| Configuration | ScriptableObjects | Equipment definitions and tuning |
| Persistence | Local versioned JSON / PlayerPrefs for non-sensitive settings | No external backend |
| Asset creation | Blender; Unity primitive placeholders | Original assets, no blocked development on art |
| Testing | Unity Test Framework, mock AR and local network clients, real phones | Repeatable tests plus actual mobile verification |
| Editor / AI | Unity Editor + VS Code + Codex local workspace | Agent can edit C# and review project; Unity provides actual builds |
| Source control | Git; Git LFS for large binary assets as needed | Rollback, review, release reproducibility |

**Reason for changing the earlier Photon Fusion plan:** the requested Wi-Fi room should work without internet. A direct LAN NGO/UTP implementation removes cloud matchmaking from the critical path. Photon Fusion may be reevaluated for a separate future internet mode; do not mix two networking frameworks in the MVP.

Pin all compatible package versions to the specific released Unity editor installed on the development machine. Do not automatically install preview packages, or blindly copy APIs from incompatible documentation. Save the resolved versions in `Packages/manifest.json`, `Packages/packages-lock.json` and `ProjectSettings/ProjectVersion.txt`.

## 3. Tools and local development setup

### Recommended AI workflow

**Primary:** Codex in VS Code (local project access).  
**Alternative:** Cursor with its coding agent, or Claude Code with a local terminal. Gemini Code Assist is another option for reviewing C# or solving errors. Use one primary editing agent at a time so they do not overwrite each other's changes. AI tools generate and modify code; Unity Editor compiles and builds the application. None should be trusted to claim mobile AR or LAN works without device tests.

Useful download/documentation links:

- Unity Hub: https://unity.com/download
- VS Code: https://code.visualstudio.com/
- Codex IDE setup: https://developers.openai.com/codex/ide/
- Blender: https://www.blender.org/download/
- Unity Learn: https://learn.unity.com/

### Machine setup (Windows / Android first)

1. Install Git and VS Code. Install Microsoft's C# tooling for VS Code.
2. Install Unity Hub, select a released Unity 6 LTS editor, and add Android Build Support, Android SDK & NDK Tools and OpenJDK through Hub. Install iOS Build Support if available for the workflow.
3. Create a **Universal 3D** Unity project named `RealityStrike` in a short, writable path, e.g. `D:\UnityProjects\RealityStrike`. Avoid sync folders initially.
4. In Unity Preferences > External Tools select VS Code or a supported C# editor; regenerate project files if needed.
5. Save this Markdown document into the project root as `AR_Laser_Tag_Implementation_Plan.md`.
6. Open the **project root folder** in VS Code, not only one C# file. Install the official Codex IDE integration, sign in with the appropriate account, and grant access only to this project as necessary.
7. Initialize Git. Use Unity's standard Git ignore patterns: exclude `Library/`, `Temp/`, `Logs/`, local builds and user caches; commit `Assets/` including all `.meta` files, `Packages/`, `ProjectSettings/`, documentation and test source. Do not commit signing keys, access tokens or credentials.
8. Make a baseline commit after Unity opens without errors. Create a branch for each milestone.
9. Keep Unity open for compilation, scene/prefab inspection, Play Mode and builds. Let Codex write scripts and reproducible editor setup code; inspect Unity Console after each change.
10. Use the copyable agent prompt in Section 17. Complete one milestone at a time.

### iOS setup

A macOS machine with a suitable Xcode version is needed to compile/sign/install the native iOS build, or a compatible macOS build service for the build step. Test on a physical ARKit-compatible iPhone; Hitesh's iPhone 15 Pro is a suitable test candidate. An Android APK cannot run on iOS. Do not delay Android validation while waiting for a Mac.

For local device installation use Xcode signing appropriate to your account. TestFlight and App Store release require the appropriate Apple Developer membership and signing setup. Before publishing, verify current store SDK and target requirements.

### Unity packages

Install via Window > Package Manager (Unity Registry), using compatible released versions:

| Package ID | Purpose |
|---|---|
| com.unity.xr.arfoundation | Core AR services |
| com.unity.xr.arcore | Android provider |
| com.unity.xr.arkit | iOS provider |
| com.unity.xr.management | Provider configuration |
| com.unity.netcode.gameobjects | Network objects, state and RPCs |
| com.unity.transport | Direct IP networking |
| com.unity.inputsystem | Touch input |
| com.unity.render-pipelines.universal | URP rendering |
| com.unity.test-framework | EditMode / PlayMode tests |

Use Unity's Multiplayer Play Mode tooling if compatible, plus a non-AR desktop test mode for network debugging. Addressables are optional only once the asset catalog justifies them. Do not add cloud Unity Gaming Services initialization, Unity Lobby or Relay for LAN.

### Player settings

- Unique bundle/package identifier, e.g. `com.example.realitystrike` until an owned identifier is selected.
- Gameplay landscape (both landscape orientations only if properly tested); safe-area-aware UI. Menu orientation can match gameplay for simplicity.
- Set Android platform, enable ARCore in XR Plug-in Management; enable ARKit on the iOS build profile. Resolve Project Validation warnings.
- Choose minimum OS based on the installed AR package/device support and target SDK based on current Unity and store requirements, rather than hardcoding outdated versions.
- Camera permission rationale: “The rear camera displays the play area and places virtual game objects.”
- For Android, verify Google Play Services for AR availability/installation and inform the user if not supported. First-run provider installation may require internet; the offline match test starts after that setup.
- IL2CPP/ARM64 for release as required. Maintain separate development builds (logging/profiling) and release builds (no sensitive diagnostics).

## 4. Project layout

```text
RealityStrike/
├── AR_Laser_Tag_Implementation_Plan.md
├── AGENTS.md                       # Short repo-specific coding instructions
├── README.md                       # Exact setup and build commands
├── Docs/
│   ├── ImplementationStatus.md
│   ├── NetworkProtocol.md
│   ├── DeviceTestMatrix.md
│   └── KnownIssues.md
├── Assets/
│   ├── _Game/
│   │   ├── Scenes/
│   │   │   ├── Bootstrap.unity
│   │   │   ├── MainMenu.unity
│   │   │   ├── Lobby.unity
│   │   │   ├── Calibration.unity
│   │   │   ├── ARGameplay.unity
│   │   │   ├── NetworkSandbox.unity
│   │   │   └── Results.unity
│   │   ├── Scripts/
│   │   │   ├── Domain/             # Pure C# rules, state, validation
│   │   │   ├── Application/        # Play flow, state machine, contracts
│   │   │   ├── AR/                 # Session, calibration, planes, token recognition
│   │   │   ├── Networking/         # LAN discovery, host, join, replication
│   │   │   ├── Gameplay/           # Virtual target, equipment, pickups, match
│   │   │   ├── Presentation/       # HUD, menus, controllers
│   │   │   ├── Effects/            # Animator, particles, audio, haptics
│   │   │   ├── Platforms/          # Network permission and native discovery adapters
│   │   │   ├── Persistence/        # Local settings
│   │   │   └── Editor/             # Reproducible scene/prefab/build setup
│   │   ├── Prefabs/                # UI, network states, loot, blasters, virtual targets
│   │   ├── Config/                 # Game rules, equipment definitions
│   │   ├── AR/                     # Reference image library and original markers
│   │   ├── Art/                    # Meshes, textures, animation, materials
│   │   ├── Audio/
│   │   └── Tests/
│   │       ├── EditMode/
│   │       └── PlayMode/
│   └── Plugins/                    # Native adapters if needed; retain licenses
├── Packages/
├── ProjectSettings/
└── .gitignore
```

Avoid giant GameManager singletons. Use assembly definitions for the domain, application, AR, network, presentation and tests where dependencies are clear. Keep third-party code separate. Unity scenes and serialized prefabs are real project assets, not just README instructions.

### Architecture and key responsibilities

| Class / interface | Responsibility |
|---|---|
| Bootstrapper | Build service registry, load local settings, start main menu |
| MatchFlowController | Lifecycle state machine, readiness and transitions |
| MatchRules | Pure C# scoring, health, ammo, elimination and timers |
| IRoomService / LanRoomService | Create, connect, leave and expose room events |
| IRoomDiscovery | Start/stop local room advertisement and browsing |
| NativeDiscoveryAdapter | Android NSD / iOS Bonjour interop |
| NetworkSessionController | NetworkManager lifecycle, routing, scene coordination |
| ConnectionApprovalHandler | Validate version, room, capacity, invite and admission |
| NetworkMatchState | Server-owned phase, match ID, timer and result |
| NetworkParticipantState | Server-owned health, ammo, score, ready and consent state |
| IARSessionService | Camera permissions, availability, start/stop tracking |
| ISharedOriginService | Local/shared coordinate mapping; validity and recalibration |
| MarkerRegistrationService | Register approved game tokens and revoke eligibility |
| VirtualTargetService | Manage original in-game targets; no human tracking |
| EquipmentController | Local input and authoritative energy/reload commands |
| LootService | Host-owned spawn/collection state and inventory transactions |
| BlasterViewController | Local virtual blaster rendering and animation |
| GameplayHUDPresenter | Subscribe to snapshots/events, update UI |
| LifecycleGuard | Pause when camera/tracking/app/network becomes unavailable |
| LocalSettingsStore | Alias, sound, vibration, accessibility, graphics settings |
| MockARService | Editor-only fake planes/anchors and virtual training targets |

Domain does not import Unity XR or Netcode. Application depends on domain + interfaces. Infrastructure implements interfaces. Presentation subscribes to state and submits commands. Only the authoritative host commits match state in a multiplayer session.

## 5. User experience and menus

1. **Main menu:** Training (offline), Create Wi-Fi Room, Join Wi-Fi Room, Settings.
2. **Wi-Fi guidance:** Explain that all devices must be on the same reachable Wi-Fi network. Provide instructions for connecting to router or hotspot through OS Settings. No forced Wi-Fi changes.
3. **Create room:** Alias, room name, player limit 2–4, set/rotate join PIN, create. Show room code, endpoint, player list, optional invite QR and lock/start controls.
4. **Join room:** Nearby room list, Refresh, enter room code and PIN, manual IP/port fallback. Clearly identify connection, permission, version or network failures.
5. **Lobby:** Player cards, explicit opt-in, leave, readiness, support and tracking status. Do not expose private contact details.
6. **Calibration:** Scan fixed marker, confirm stable alignment; show progress/quality and retry.
7. **Gameplay:** Live rear camera; original virtual blaster; game crosshair for approved virtual targets, health, energy, score, reload, fire, pickup, pause/exit; tracking alert.
8. **Results:** Scores, virtual elimination status, match outcome, rematch and leave.
9. **Settings:** Graphics quality, audio, haptics, left/right-handed HUD option, large buttons, reduced flashing and accessibility.
10. **Error/unsupported screen:** Meaningful explanations, recovery actions and offline training availability where supported.

Use a clean sci-fi laser-tag style, strong contrast against varied camera backgrounds and unobstructed view of the physical surroundings. Avoid gratuitous gore or realistic harm effects. Do not copy another game's UI, characters, maps or art. Prototype with primitive art first.

## 6. Offline local Wi-Fi networking (core requirement)

### 6.1 How the room works

```text
                Router / local Wi-Fi
              (internet not required)
                        |
        +---------------+--------------+
        |                              |
  Phone A: host                 Phone B: client
  Unity + AR                    Unity + AR
  NGO server + local player     NGO client
  e.g. 192.168.1.24:7777          connects to host endpoint
        |
  Phone C and D join the same room
```

One phone is simultaneously server and player when using NGO Host Mode. Each client communicates directly with that host over the LAN. Every device runs independent AR tracking. Only game state/messages are exchanged, never camera streams. No remote servers, cloud credentials or internet-dependent authentication.

Supported topology goals:

- Two or more phones on one Wi-Fi router, including a router whose internet cable is disconnected.
- One phone enables its hotspot, another connects and joins. Validate separately per OS/device.
- Android/Android, Android/iOS and reversed host roles.
- A desktop editor can host a non-AR sandbox during development.

A shared SSID alone does not guarantee client reachability. Guest network isolation, hotspot peer restrictions, VPNs, OS permissions, multiple interfaces and firewall rules can block direct traffic. Hotspot interoperability is a device-tested goal, not a universal promise. If necessary, use a normal private router instead. Never require port forwarding or exposure to the public internet.

### 6.2 Direct connection first (Milestone 2)

Create a persistent `NetworkManager` GameObject with a compatible `UnityTransport` component. Configure NGO network prefabs and connection approval. Use default UDP game port 7777 (configurable); surface port conflicts and allow retry. Select and display the active LAN address, not loopback, cellular or VPN addresses.

Illustrative startup calls (verify signatures against installed NGO and UTP versions):

```csharp
// Host: game port 7777; listen on IPv4 interfaces.
// Restrict intended participation to the private local network.
transport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
bool hostStarted = networkManager.StartHost();

// Client: hostIp is entered/discovered by player, validated before use.
transport.SetConnectionData(hostIp, 7777);
bool clientStarted = networkManager.StartClient();
```

These are API examples, not a complete component. Check actual connection callbacks; StartClient returning true means startup was initiated, not that the client was admitted. Handle timeout, rejection, invalid endpoint, disconnect, network changes and shutdown. Do not leave a listener active after room exit. Use the direct-address setup from Unity's official NetworkManager documentation.

Initial acceptance test: Android host creates a room. Client on same router enters host IP and port, joins and sees both player aliases. Disconnect router WAN, turn off mobile data on phones while retaining Wi-Fi, and repeat a full match.

### 6.3 Automatic discovery (Milestone 3)

Use platform DNS-SD service discovery rather than raw broadcast everywhere:

- Host advertises a service type such as `_rstrike._udp` using Android NSD (`NsdManager`) and Apple Bonjour. Native implementations must use their platform-supported APIs.
- Advertise only public room metadata: room UUID/code, protocol version, name/alias, game port, lobby/full/in-progress status, slot count. Never include an invite secret in discovery metadata.
- Clients browse this specific service type, resolve endpoints, deduplicate by room UUID, filter incompatible protocol versions and remove stale services. Stop discovery when leaving join screen.
- Use native-to-C# callbacks with main-thread marshaling; unsubscribe and dispose on shutdown.
- Room codes locate discovered rooms; they are **not** globally routable addresses. If discovery cannot work, the host shows actual LAN IP and port for manual entry. Room-specific invite QR can optionally carry endpoint and room UUID (no need to embed private approval credentials); implement after direct join is proven. Stop QR camera use before AR session starts.
- Avoid unmanaged background browsing. Advertise only while the lobby is accepting joins. Handle resolution timeout and multiple network adapters. For MVP support IPv4; document and test any IPv6-only limitations.

Discovery is convenience; direct IP must always remain available if OS permission and network reachability permit it.

### 6.4 Private room admission

Use a randomly generated room UUID, a short human-friendly discovery code and a separate private join PIN or invite token. Configure NGO connection approval before starting the host.

Approval checks: compatible protocol/build version; room ID; room open; available slots; bounded, sanitized alias; correct invite credential; no duplicate active participant; explicit host admission if enabled. Rate-limit repeated rejected attempts. Room capacity includes the host. Do not treat a short code or PIN as cryptographic security. Never log invite tokens.

Client joins the lobby first and is not eligible for game participation until explicit opt-in and readiness. Host starts countdown only when all required clients are admitted, calibrated and ready. Close joining once the match starts; no late joins in MVP. Host can remove a participant, then revoke token assignment and update the roster. Reject all untrusted client-supplied state changes.

A peer-hosted prototype over a trusted, private network is not a secure competitive internet service. PIN admission alone does not provide encryption or protection from a compromised host. Review transport authentication/encryption options before wider release; do not invent a custom crypto protocol or claim traffic is encrypted unless configured and verified.

### 6.5 Mobile platform networking permissions

- **iOS:** include `NSLocalNetworkUsageDescription` in Info.plist, e.g. “Find and join private Wi-Fi game rooms.” Configure `NSBonjourServices` with the service type for Bonjour discovery, and `NSCameraUsageDescription` for AR. Handle denial and provide retry/Settings guidance. Raw multicast/broadcast on iOS may require Apple's multicast networking entitlement; standard Bonjour service discovery avoids depending on raw broadcasts. Use a reproducible Unity build postprocessor and test on a physical iPhone.
- **Android:** verify INTERNET permission for sockets (local connections do not imply internet use). Review network-state permissions if checking connectivity. For target SDK 37+ Android 17 local network access is guarded by runtime permission; implement the appropriate ACCESS_LOCAL_NETWORK permission flow for direct connections/hosting, and do not request that new permission on incompatible lower-target configurations. Review current Android guidance at build time. NSD and Wi-Fi multicast reception details vary by OS version; prefer system APIs, only request a multicast lock if actually needed, and release it promptly.
- OS network permission and camera permission are separate. No discovery until user deliberately selects Create/Join. Show denied states; never loop permission prompts. No location or contacts collection for this MVP.
- After app pause, loss of network, camera unavailability or route change, pause local participation and match as appropriate; return to lobby if the host is gone.

## 7. Multiplayer state and data contract

### Match lifecycle

`Idle -> Lobby -> Calibrating -> Ready -> Countdown -> Playing -> Finished -> Rematch/Lobby`

`Paused` and `Aborted` are explicit states. Host authorizes state transitions. Clients never independently advance match phase. Networking and AR state are distinct; a connection does not mean calibrated or ready.

### Networked persistent state

| Object | Fields |
|---|---|
| Session | RoomId, protocol version, player limit, match epoch |
| Match | Phase, start/end network time, seed, mode, scores, result |
| Participant | Session player ID, alias, team, ready, opt-in, calibration valid, health, energy, reserve, score, eliminated, connected |
| Game token | Token ID, approved participant mapping, active/revoked |
| Virtual target | Target ID, associated game token/score state, shared virtual pose, active |
| Loot | Unique ID, type, shared pose, active/collected, amount |

Implement NGO NetworkVariables / NetworkLists appropriate to types, with server-write access. Use fixed-size serializable structs and bounded strings where required. Use ownership/sender checks; do not trust a claimed player ID. Share temporary cosmetics through events, persist final state through networked properties. Clients read snapshots and interpolate only visual objects.

### Events and commands

Client requests: Join, Consent/Withdraw, Ready, CalibrationStateChanged, virtual-target interaction, Reload, Pickup, Pause/Leave, RematchReady.

Host publishes: ParticipantJoined/Left, MatchPhaseChanged, authoritative state deltas, target/loot availability, action accepted/rejected, match results. Use RPC APIs supported by the pinned NGO version; choose reliable delivery for state-changing requests and carefully selected unreliable updates only for non-critical visual feedback. Use per-round IDs/sequence IDs to reject duplicates and stale events. Rate-limit requests and reject impossible values, malformed IDs and wrong phases.

Only the host applies scoring/health/energy/loot changes. Input and animations are local presentation; authoritative game state wins. No upload of camera images, real-world people positions, face data, or background tracking. Use the shared coordinate system only for virtual game objects.

Use network time for match timer and reload end time. Clamp values, consume and reward in a single transaction on host, reject duplicate actions and prevent player-state mutation by others. Reset every temporary object/state when rematching. If host disconnects, show “Host left — match ended”, dispose old services and return to main menu; host migration is deferred. If a client disconnects, revoke participation immediately. Reconnect by returning to the lobby, no mid-match restoration for MVP.

## 8. AR setup, tracking and virtual items

### 8.1 AR scene

```text
ARGameplay
  AR Session
  XR Origin (Mobile AR)
    Camera Offset
      Main Camera
        AR Camera Manager
        AR Camera Background
        BlasterView
    AR Plane Manager
    AR Raycast Manager
    AR Anchor Manager
    AR Tracked Image Manager
  SharedWorldRoot
  GameSystems
  HUD Canvas
  EventSystem
```

Initialize only after permission/availability checks. Use AR Foundation's platform provider, camera background and tracked pose; do not combine an unrelated webcam plugin and AR camera. On Android and iOS verify correct camera orientation and URP background rendering. For training/editor, allow a mock AR provider to test game logic without a physical camera.

Track AR session state and show scanning/limited tracking alerts. Disable game interactions while unavailable. Stop unsupported subsystems cleanly. Test background/resume and camera interruption. Avoid leaving duplicate XR Origins or cameras after repeated matches.

### 8.2 Game-token identity and participation

Each consenting participant receives an original game ID and a unique visual registration card from a small known reference image library. At registration, scan the token deliberately and bind that ID to the current room participant. Require explicit consent, no identification from faces or bodies; revoke immediately on leave/pause/withdraw. Use cards/virtual objects in a designated playing area; not general-purpose person recognition.

Use `ARTrackedImageManager` with reference image assets and correct physical dimensions. Create a separate fixed marker for world origin. Unknown IDs must never affect score. Never infer an active target from stale or ambiguous recognition. Registration establishes a game token, not verified personal identity. Tracking of moving cards varies between providers, so the first release uses registered virtual target objects associated with the game tokens rather than automatic physical-person hit recognition. The host validates only the match-registered virtual target and authorized game event. No general-person detection or targeting system.

### 8.3 Shared coordinates

Each device's AR origin is local and can drift. To make a virtual ammo pack appear at the same physical spot:

1. Place one stationary reference image at a designated safe calibration point.
2. Each player scans the same origin, with orientation/scale defined consistently.
3. Compute a rigid local-to-match transform (positions AND rotations). Freeze a valid calibration based on stable tracking. Do not use local Unity world coordinates directly as shared coordinates.
4. Store only shared virtual object transforms on the host; clients convert to their local AR world under SharedWorldRoot.
5. If tracking is lost or the marker moves, pause interactions and recalibrate rather than silently dragging virtual objects into inconsistent locations.
6. Compare a few placed virtual objects on real phones; record measured alignment differences and set the acceptable threshold after a device spike.

Pure Unity example for virtual object translation:

```csharp
public Vector3 WorldToMatch(Vector3 worldPosition)
    => sharedOrigin.InverseTransformPoint(worldPosition);

public Vector3 MatchToWorld(Vector3 sharedPosition)
    => sharedOrigin.TransformPoint(sharedPosition);

public Quaternion WorldToMatchRotation(Quaternion worldRotation)
    => Quaternion.Inverse(sharedOrigin.rotation) * worldRotation;

public Quaternion MatchToWorldRotation(Quaternion matchRotation)
    => sharedOrigin.rotation * matchRotation;
```

Assumes a correct, fixed, unit-scale sharedOrigin. Provide an Editor mock, validate coordinate math in EditMode and do not assume perfect physical alignment. ARCore Cloud Anchors are optional future work only; they rely on cloud access and are not needed in the offline MVP.

## 9. Offline training and game systems

Training is a local game mode using the same MatchRules, EquipmentController and virtual loot logic without a network host. Use clearly synthetic training targets placed on AR planes. Add mock mode for Editor tests.

### Initial tuning (only game balance defaults)

| Setting | Default |
|---|---|
| Player game health | 100 |
| Energy cells per magazine | 30 |
| Starting reserve | 90 |
| Reserve cap | 180 |
| Reload duration | 1.5 seconds |
| Ammo pack | +30 cells |
| Health kit | +25 HP, capped at 100 |
| Match duration | 3 minutes |
| Players | 2 initially; 4 once verified |

Keep all numeric game tuning in ScriptableObjects. Expose parameters so adjustments require no code edits. Use purely virtual score/health penalties from registered in-game targets or pre-scripted training events; no real-world harm model.

### C# rule classes

- `HealthState`: current/max, clamp penalty/heal, detect virtual elimination once, never negative/over-cap.
- `EnergyInventory`: magazine/reserve, consume, start reload, finish reload once using shared time, collect energy; block reload when already full/no reserve.
- `MatchRules`: match phase, opt-in, ready, eligibility, scoring, end condition. Encapsulate host rules independent of NGO.
- `ActionResult`: accepted/rejected, reason, state revision; UI translates result to useful message.
- `EquipmentDefinition` (ScriptableObject): display name, magazine, reserve cap, reload time, prefab, clips and visual effect references.
- `MatchConfig` (ScriptableObject): player range, duration, points/energy settings and permitted game mode.

Authority should commit only accepted transactions to the replicated state. UI must not directly modify authoritative values.

## 10. Virtual blaster, input and animation

Create an original, toy-like sci-fi blaster prefab using primitives initially, followed by an original Blender model. Render it relative to the AR camera. Use separate layer/materials or an appropriate URP view-model rendering setup if camera near-clipping or environmental occlusion affects legibility. Never modify tracked camera movement to simulate recoil; animate only the virtual view model.

Prefab:

```text
EnergyBlaster
  ViewModel
  Animator
  EnergyFlashVFX
  AudioSource
  BlasterViewController
```

Animator states: Equip -> Idle -> Fire -> Idle; Idle -> Reload -> Idle; Holster; Empty feedback. Use visual recoil, soft energy-flash, reload movement, optional haptics, and game audio. Ensure one-shot animation callbacks cannot create ammo or scoring. Reload duration and consumption are domain/network rules, not animation events.

Input System actions: Fire, Reload, Pickup, Pause. Buttons use clear local state and reject unavailable actions; do not require device gestures beyond camera-based virtual object viewing. Pause disables interactions. Start with one blaster, not an arsenal. Add alternative fictional equipment and digital energy power-ups after MVP.

## 11. Shared ammo and health pickups

1. Host detects a floor/safe horizontal surface and chooses a virtual loot spawn point.
2. Convert pose to shared match coordinates; generate a stable loot ID.
3. Spawn a host-owned network loot object or publish its authoritative record.
4. Each client renders that same item under its calibrated SharedWorldRoot.
5. Player deliberately selects/picks up an eligible visible virtual crate; no incentive to rush physically.
6. Host validates active match, consent/registration, valid calibration, known item, uncollected state, inventory limits and request uniqueness.
7. Commit collection and item state atomically (only first accepted). All devices receive updated inventory and disappearance.
8. Play local collect animation, sound and feedback.

Use a visible floating crate, slow spin, clear optional interaction prompt, short non-flashing animation, and return pooled effects after use. Test no negative counts, cap behaviour, simultaneous attempts, replayed request, invalid item ID, reset and disconnect. Avoid treating client-side deletion as authoritative. If tracking fails, keep loot state synchronized but pause AR interaction.

## 12. Reliability, privacy and performance

- AR camera data remains local and transient. Do not save raw images, video, person identities, precise geographic location or voice recordings.
- Local alias/settings only; no account, ad identifiers, analytics or marketing SDKs. Provide clear participation exit and user control.
- Do not expose LAN listener beyond the trusted network intentionally. Close/clean up all services when a room ends.
- Keep gameplay in foreground; pause on loss of focus, app background, phone call, tracking loss or unsafe environment.
- Limit dynamic lighting, post-processing, shadow resolution, mesh count and texture size. Pool recurrent effects. Avoid per-frame allocations.
- Aim for stable 30 FPS minimum on tested supported devices, 60 FPS where sustainable. These are engineering targets, not measured results.
- Keep network traffic bounded; do not replicate at render FPS or transfer media. Profile data rate and actual LAN latency. Decide tick rate after profiling with 2 and 4 devices rather than over-tuning early.
- Monitor thermal throttling, battery and AR tracking over a 20–30 minute real-device session. Offer low-quality mode and reduced flashes; accessibility text is readable over any camera background.
- Use safe, controlled private play area for all physical tests. Clear occlusions and hazards; allow stationary play.

## 13. Testing matrix and definition of done

### Automated EditMode tests
- Health clamp, heal cap, elimination one time, no action after elimination.
- Ammo consume/reload caps, repeated reload completion rejection, reserve depletion.
- Match transitions, invalid states, clock/timer.
- Room approval: correct/incorrect invite, version, capacity, duplicate and malformed input.
- Consent withdrawal and token revocation.
- Duplicate transaction and simultaneous loot collection; exactly one winner.
- Coordinate conversion round-trip and rotation consistency.
- Session teardown and rematch reset.

### PlayMode / sandbox tests
- Host and client with mock AR, actual NGO connection, state replication and room callbacks.
- Two clients see consistent player/loot state; no conflicting local mutations.
- Restart/connect/leave 10 times without leaked NetworkManagers, cameras, sockets or callbacks.
- Stop host; all clients receive disconnect and recover to lobby. Test packet loss/latency using supported network simulator tools.
- Network state resets between match epochs; stale requests cannot affect new match.
- UI navigation, join errors and permission states are not blank/unresponsive.

### Real device test checklist

| Test | Passing result |
|---|---|
| Android A host + Android B | Both see lobby and complete match |
| Android host + iPhone client | Same |
| iPhone host + Android client | Same |
| iPhone host + iPhone client (when devices available) | Same |
| Private Wi-Fi, WAN unplugged, mobile data off | Create/join/play/finish still works after provider installed |
| Supported Android/iOS hotspot roles | Verified host/client pair works; record failures honestly |
| Discovery denied/unavailable | Helpful error; manual IP works if permitted/reachable |
| Invalid PIN/full room/version mismatch | Clear rejection, no crash |
| Guest network with client isolation | Show meaningful troubleshooting, no hanging |
| Camera denied / local network denied | Explain separately, allow retry or safe exit |
| Unknown marker / consent revoked | No valid game interaction with that token |
| AR tracking lost / drift | Pause, prompt recalibration, no stale interactions |
| Shared crate | Same virtual crate location within measured accepted tolerance |
| Two players choose same crate | At most one authoritative collection |
| Health/elimination | Agrees across clients; correct results |
| App background/call/network lost | Pause/remove participant, recover cleanly |
| Host closes app | Match ends, clients return to lobby |
| Low light / texture-poor room | User sees tracking status and can stop |
| Long session / repeated rematch | No material memory leak, thermal or crash issues |

Record editor version, package versions, phone models, OS, network type, permissions, FPS, thermal notes and steps to reproduce. Mark **not tested** where device access is missing. Avoid declaring ready for launch until required real-device tests passed.

## 14. Milestone implementation plan

Every phase is a vertical slice with a working build, tests and Git checkpoint. The coding agent must stop at the specified gate and wait for device verification where necessary.

| Milestone | Implement | Gate |
|---|---|---|
| M0 Setup | Unity project, dependencies, Git, scenes, build scripts, documentation | Clean compile; empty Android build installed |
| M1 AR training | Rear camera, floor plane, virtual target, one blaster, HUD, rule tests, reload and feedback | Android offline training complete |
| M2 LAN direct rooms | NetworkSandbox, host/client, address entry, admission, ready, disconnect, match state | Two real phones join without internet, no AR yet |
| M3 LAN UX | Nearby discovery, room code, PIN, manual IP fallback, permission states, hotspot test | Both OS builds discover/join where supported; fallback tested |
| M4 Multiplayer game | Host-authoritative health, score, energy, timer, results and rematch, fake targets | Full synchronized match in sandbox |
| M5 Shared AR | Fixed origin, registration/consent, virtual targets, tracking state, pause/recalibrate | Real Android/iOS pair aligned and complete match |
| M6 Loot | Shared ammo/health packs, atomic collect, UI and effects | Both phones see same items and correct inventory |
| M7 Polish | Original assets, menus, accessibility, audio, haptics, profiling, device fixes | Repeat complete offline match on tested device combinations |
| M8 Closed beta | Build/sign/test, known issues, license audit and local-network privacy checks | APK and signed iOS build tested; release deferred until approved |

**Planning estimate:** 1–2 weeks for a basic camera/training slice; roughly 2–4 months for a solid private LAN multiplayer MVP for a Flutter developer learning Unity. Device compatibility, AR alignment and iOS networking can extend this. AI assistance may accelerate code generation but cannot remove real device testing. No promised delivery date.

### Initial seven development sessions

- Session 1: Unity Hub, project, Codex, Git, M0 compile and Android install.
- Session 2: AR session and rear camera; test on an ARCore-supported phone.
- Session 3: Plane detection and first virtual object; mock AR test.
- Session 4: Minimal gameplay HUD and one original placeholder blaster.
- Session 5: Health/ammo/reload domain with unit tests and offline training.
- Session 6: NGO Host/Client in NetworkSandbox; local address join.
- Session 7: Real two-phone same-Wi-Fi test with WAN disconnected; fix transport before expanding.

These are task order suggestions, not a promise that each completes in one day.

## 15. How to run and build

### Unity Editor
- Open project via Hub. Wait for package import and compilation. Resolve red Console errors.
- Add scenes to Build Profiles, with Bootstrap first.
- Use a menu command or documented scene setup tool for reproducible scene/prefab wiring. Commit generated assets after verification.
- Open NetworkSandbox and test mock AR host/client; use separate editor instances or standalone development player as supported. Play Mode exits must dispose network sockets.
- Run tests through Window > General > Test Runner (EditMode and PlayMode). For CI, find the installed Unity executable and use version-appropriate batch mode flags, e.g. `-batchmode -projectPath <project> -runTests -testPlatform EditMode -testResults <file>`. Do not call a build verified unless editor process exits correctly and artifact exists.
- Never invoke a Unity batch process on the same project while another editor instance has the project locked.

### Android APK
1. File > Build Profiles (or Build Settings depending on installed editor); select Android and switch platform.
2. Development build for first tests. Connect Android device over USB, enable developer options/USB debugging and authorize computer.
3. Build And Run to phone, or Build APK to a known `Builds/Android/RealityStrike-dev.apk` path and install with `adb install -r` when appropriate.
4. Test camera and permissions. Capture relevant Logcat output/Unity Console for Codex; omit secrets.
5. Install identical compatible builds on both phones. Connect to same local Wi-Fi; host creates room, shows IP, other joins. Verify with WAN disconnected/mobile data off.
6. For store later, prepare signed AAB and keep signing credentials private.

### iOS
1. On Mac, open the same Git revision and editor version, with iOS support; switch build profile to iOS.
2. Build Unity Xcode project. Open generated project/workspace in Xcode as appropriate.
3. Configure your owned bundle ID, signing team and device; verify camera/local network descriptions and Bonjour services in the generated Info.plist.
4. Build/run on physical iPhone. Check Xcode logs, permissions and network pairing; test both iPhone-as-host and iPhone-as-client. Do not regard simulator-only testing as AR validation.
5. Record differences in Docs/DeviceTestMatrix.md.

## 16. Costs, release decisions and troubleshooting

### MVP costs
- Unity Personal: free if eligible under Unity licensing.
- Unity AR packages, NGO and Unity Transport: no separate cloud subscription required for this LAN design.
- Blender / basic placeholder assets: free. Professional original assets optional, defer spending.
- Local Wi-Fi router or hotspot: use existing hardware.
- AI agent: depends on existing plan and usage allowance. No need for multiple paid coding agents; use Codex first.
- Firebase, Photon, Relay, server hosting, ads: **not included; no mandatory monthly cost** for the offline MVP.
- Android sideloading/dev testing: no Play Store publication account required for local development.
- Google Play developer account: published registration fee USD 25 one-time when public distribution is required.
- Apple Developer Program: USD 99 per membership year or local equivalent when needed for distribution; local device testing/signing options differ.
- Mac access, devices, paid assets, taxes and labour are additional if needed. Verify fees and eligibility at purchase time. Do not buy anything before the first real-device gate unless needed.

### Troubleshooting quick guide

| Symptom | Check first |
|---|---|
| Black camera | Permissions, provider availability, AR Session and camera background, URP validation |
| AR objects jitter | Tracking state, reference marker size/quality, lighting, calibration validity |
| Phone cannot join | Same reachable LAN, host active, correct address/port, local network permissions, guest isolation/VPN/firewall |
| Room not in list | Advertisement/discovery lifecycle, Bonjour/NSD permission, service type, multicast restrictions, manual address fallback |
| Connection starts but join fails | Approval callback, version/PIN/limit, explicit connection completion |
| Players disagree on ammo | Server-only writes; command duplication; use network state for HUD |
| Loot appears in different place | Shared origin rotation/scale mismatch, drift, recalibration |
| Pickup awarded twice | Atomic host transaction, unique loot ID and duplicate rejection |
| Android build fails | Check Editor.log and dependency SDK/NDK versions from Hub, package compatibility and XR validation |
| iOS joining fails | Local network permission, Bonjour declaration, correct host interface; test on physical device |
| App becomes hot | Profile frame time, allocation, effects, camera and thermal load; lower quality |

## 17. Prompt to paste into Codex in VS Code

```text
You are the Unity C# engineer for RealityStrike. Read
AR_Laser_Tag_Implementation_Plan.md fully before making changes.

Goal: a working Android/iOS private offline-LAN AR laser-tag MVP in
Unity, with camera, fictional animated equipment, registered opt-in
virtual game targets, virtual game health, ammo, reload, shared
virtual loot and local Wi-Fi rooms. NO Flutter, NO ads, NO Firebase,
NO paid/cloud backend, NO internet matchmaking, NO Photon, and NO
human recognition or arbitrary person targeting.

Use a stable installed Unity 6 LTS, AR Foundation with ARCore/ARKit,
Netcode for GameObjects and Unity Transport. Pin compatible package
versions. Direct IP LAN first, then local service discovery and room
code, with manual IP fallback. Design for a router without WAN and
supported hotspots; validate permissions and device interoperability.

First inspect the actual repository, Unity editor version, existing
manifest, scenes, settings and files. Do not create a different
framework or delete existing usable assets. If Unity isn't installed
or the project hasn't been created, tell me the exact manual steps.

Implement M0 only first, following the plan's structure. Establish
a clean compile, reproducible scene/prefab setup, README and Git
checkpoint. Do not pretend missing scenes, references or packages are
configured. Use editor-generated assets and keep meta files. Document
anything requiring an Inspector click or hardware permission.

Write or update Docs/ImplementationStatus.md with each completed task,
files changed, exact build/test commands and results, blockers and
known limitations. Run tests/compile where the environment permits.
If you cannot run Unity, explicitly mark unverified; I will run the
build and provide console output/device results. Never claim Android
or iOS passed if no physical device build was tested.

After M0 passes, propose the smallest next milestone. Implement only
that milestone after approval. Preserve functioning code and tests.
No unrelated refactors, asset purchases, credentials, advertisements,
or remote services. Stop at each real-device testing gate.
```

After M0, use prompts like: “Read the implementation plan and current status. Implement M1 only. Create the actual Unity scripts and reproducible scene setup, run tests available locally, give me exact Inspector/build steps and stop for device verification.” For any error, paste full relevant Console/Logcat diagnostics and ask Codex to investigate the root cause rather than rewriting the project.

## 18. Reference documentation (official)

Use the documentation that matches the installed versions; links are starting points, not a guarantee of future package compatibility.

- Unity AR overview: https://docs.unity3d.com/Manual/AROverview.html
- AR Foundation manual (6.1 sample version): https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/index.html
- NGO NetworkManager direct connect reference: https://docs.unity.cn/Packages/com.unity.netcode.gameobjects@2.5/manual/components/core/networkmanager.html
- Android NSD: https://developer.android.com/reference/android/net/nsd/NsdManager
- Android local network privacy: https://developer.android.com/privacy-and-security/local-network-permission
- Apple local network privacy TN3179: https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy
- Apple local network usage description: https://developer.apple.com/documentation/bundleresources/information-property-list/nslocalnetworkusagedescription
- Unity Learn: https://learn.unity.com/
- Codex IDE setup: https://developers.openai.com/codex/ide/
- Unity Personal eligibility: https://unity.com/products/unity-personal
- Google Play account setup: https://support.google.com/googleplay/android-developer/answer/6112435
- Apple membership and enrollment: https://developer.apple.com/help/account/membership/program-enrollment

## 19. Decisions and known limitations

- Assumption: Wi-Fi multiplayer means a private local network, with internet not required for the match. This plan intentionally switches from Photon Fusion to NGO/UTP; remote play can be a later independent decision.
- Phone hotspot support depends on platform/network policy and must be tested. Discovery can be blocked even if direct connections work. Some networks block all peer-to-peer traffic and require a reachable private router.
- Registration uses explicit game tokens and virtual targets, not reliable detection of real people; moving marker tracking and shared alignment are not guaranteed.
- Android is first development platform; iOS requires separate Xcode signing and physical-device verification.
- Purpose of this document is a complete implementation specification and AI-agent handoff. No Unity binaries or tested codebase have been produced yet. Sample APIs should be compiled against the packages selected in M0.
- Original reel was not verified; this is an original design built from Hitesh's described gameplay. Monetization, accounts and cloud networking remain on hold.

**The first successful milestone is not “every feature implemented.” It is a real phone running an AR camera demo. The first true multiplayer milestone is two phones finishing a synchronized match using only reachable local Wi-Fi.**
