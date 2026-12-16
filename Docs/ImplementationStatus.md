# Implementation status

## Camera Duel & Tactile Blaster update | 0.4.1 (7)

Branch `milestone/camera-duel`. Upgraded weapon visuals, motion, ADS aiming, HUD combat feedback, and multiplayer player-vs-player targeting/health reduction:

- **Blasters, Graphics & Reload Animation (`ArcadeShells`, `BlasterView`, `ShieldView`)**: Scaled first-person weapon framing up for proper foreground presence (`1.42x` hip-fire, `1.36x` ADS). Separated animated magazine (`mag`) and reciprocating blowback bolt (`bolt`) transforms for real shot bolt action and a 5-stage tactical reload (weapon cant, physical mag drop, mag slam seat, charging handle/bolt rack, settle). Upgraded Striker L desert camo, Sunbeam luminous plasma vents, Comet M wood/steel detail, open EOTech-style holo optic, tucked forearm/gloved grip, and 3D hexagonal energy shield (`Shield.prefab`).
- **Per-Weapon Audio (`ArcadeSound`, `BlasterView`)**: Synthesized distinct shot and 3-stage reload audio per blaster (`Sunbeam` plasma pulse + charge chime, `Striker L` crisp 5.56 carbine snap + polymer reload, `Comet M` heavy 7.62 low-end boom + steel bolt rack), plus dry-fire empty clicks (`Empty`) and crit/normal hit confirmation (`Hit`).
- **Combat HUD & Reliable Hit Counting (`TrainingHud`, `HoldFire`, `RoomRules`, `CameraDuel`, `MultiplayerRound`)**: Added circular `AIM` button, 30-segment ammo bar, center hitmarker flash, red edge damage vignette, instant pointer-down firing in `HoldFire` (without breaking test clicks), `ShieldRadius = 148` with `CritRadius = 62` (`25` dmg crit / `20` dmg outer shield), direct tap-on-shield aiming, and a live `RE-CENTER` button during Camera Duel.

- **Camera -> Location Permission & Arena Motion (`ArenaMotionService`, `RoomScreen`)**: Requests Camera permission first, then Location permission (`ACCESS_FINE_LOCATION`) when entering `WI-FI ROOMS` (without blocking play if Location is denied). Syncs player arena displacement (`Move`) using `StepCounter` + orientation or accurate outdoor GPS (`<= 8m`), plus live target distance (`3 M`).
- **Shared Virtual Pickups & HUD (`LootView`, `RoomRules`, `LanRoomService`, `TrainingHud`)**: Added atomic shared ammo (`+30` reserve) and health (`+25` HP) crates (`Loot.prefab`) with floating `2 M` circular pickup badges, `NEED AMMO` low-ammo alert, and `LIGHT` torch toggle.

Verification on 16 December 2026:
- `powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 Prepare` exited 0 (rebuilt prefabs including `Shield.prefab` and `Loot.prefab`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 EditMode` passed `24 passed, 0 failed` (including `AtomicLootCollectionAndArenaMoveSync`, `DuelHealthReductionWorksPastFiveSecondsAndSupportsTargetedMultiPlayer`, and `Loot` + `Shield` prefab validation).
- `powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 PlayMode -Preview` passed `6 passed, 0 failed` (`DeviceRoomTests.JoinPhoneHost` skipped without `RS_TEST_ADDRESS`), including `DuelRoomHealthReductionAndAds` and captured `Logs/M1-CameraDuel.png` showing `RivalTwo 50 HP • 3 M` and floating `AMMO 2 M` / `+HP 2 M` crates.
- `powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 Build` exited 0, producing `Builds/Android/RealityStrike-M4-DroneRush.apk` (77,410,452 bytes, SHA-256 `A4A64C590F87572B9D2407C3DD193FA05AF08A0EF5A2257E449F81627411C244`; `aapt` verified `CAMERA`, `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION`, `INTERNET`).
- Installed and launched on connected Redmi A5 (`863d005830483036345113154c377c`, `192.168.1.17`) and verified on-device: Android's sequential Location permission prompt (`GrantPermissionsActivity`), `LocationTracker` lifecycle, live `CAMERA DUEL` vs `DeviceRoomTests.JoinPhoneHost` (`1 passed, 0 failed`), floating `AMMO 2 M` and `+HP 2 M` 3D crates, `AIM` holo-sight crit hitmarker (`CRIT Studio +25`), rival HP reduction (`100 -> 80 -> 55 -> 0`), and match finish at `120` points. Samsung `RZ8R32G9HWL` was disconnected from USB at install time.

## Drone Rush multiplayer | 0.4.1 (7)

The 0.4.0 two-phone round finished with matching results. Version 0.4.1 moves Android permission completion onto the player loop. It built, installed and rejoined the room on both phones with permission already granted. The first permission prompt has not been retested. The full offline check is still open. Unity reported four persistent allocations at Editor shutdown. Builds/Android/RealityStrike-M4-DroneRush.apk verified with v2 signing and SHA-256 540BB9E0617DABB6E464BA8F72B541DFFAE14733560C488A8B3FF17569E0B850.

Branch milestone/m4-camera. Playable multiplayer was prioritized before M3 discovery. Manual private IPv4 and PIN entry remain in NetworkSandbox. Use M4.ps1 on this branch. Version 0.2.0 clients must update.

The LAN service survives the transition into ARGameplay. The host validates the sender, session, epoch, command sequence, drone ID, tap position, game clock, ammo, reload and cooldown. A single drone can award points once. The 60-second match uses shared screen coordinates over each local camera or a plain fallback. Physical space alignment, person tracking and player-versus-player hits are outside this mode. A pause overlay leaves the clock running. Rematch resets the room and requires fresh ready votes.

The automatic suite passed 22 Edit Mode tests and five Play Mode tests. DirectRoom exercises a real loopback pair, scene transition, scoring by both players, reload, disconnect, reset and rejoin. The separate optional Editor-to-phone test requires a running host and was skipped in this suite. Logs/M1-DroneRush.png shows the synthetic Editor view.

## M2 direct LAN rooms | 0.2.0 (5)

Branch milestone/m2-lan. The Redmi A5 hosted complete 30-second room tests with a Unity Editor client and then a vivo V2355 phone over the LAN. Both phones reached Finished. The offline check remains pending because mobile data was enabled. See DeviceTestMatrix.md.

- NetworkSandbox is reached from Wi-Fi Rooms. RoomRules handles admission, readiness and host-controlled lobby, countdown, running, finished and aborted states. LanRoomService uses NGO 3.3.0 and Unity Transport 6.7.0. It sends reliable roster and phase updates and uses network time for the timer. Only the sender's own readiness can be requested. No AR, score replication or discovery in this scene.
- The manual address, port and generated six-digit PIN identify a private session. The session identifier and epoch scope ready messages. PINs are not encryption. Use a trusted private network. Backgrounding exits the room. The default limit is four including the host.
- Unity 6000.7.0f1 passed 21 Edit Mode and 5 Play Mode tests including a real loopback pair. A separate live Editor client test passed against the phone. The conditional DeviceRoomTests test skips when RS_TEST_ADDRESS is absent. The Android build succeeded with the existing four persistent allocations warning at Editor shutdown.
- Builds/Android/RealityStrike-M2-LAN.apk is a v2-signed development build for ARM64, minimum API 26, target 36. SHA-256 2E6951E81DF69583F831A8795A3779C2AE23460156A9B44405F647B628B3CD55. Run M2.ps1 for this branch. Use milestone/m1-loadout to reproduce version 0.1.2.

## M1 visual update | 0.1.2 (4)

The three solo loadout slots now use original 3D meshes in graphite, desert sand and walnut with steel. The loadout and first-person views share the same prefabs. The display has its own framing and reduced preview motion. Gameplay recoil, sound, scoring and saved slot IDs are unchanged.

To regenerate the mesh assets after editing ArcadeShells, choose **Reality Strike > Rebuild training models** in Unity. Run M1.ps1 PlayMode -Preview with Unity closed to check the rendered loadout and synthetic gameplay frames in Logs.

Unity passed 13 Edit Mode tests and 3 Play Mode tests. The Android build succeeded with the recurring four persistent allocations warning at Editor shutdown. APK v2 signature verified. The 60,061,873-byte ARM64 APK at Builds/Android/RealityStrike-M1-loadout.apk has SHA-256 D102CEDCB6CA3AEEC0EC76102DD2CB162FFA4A875509864F346394AC5C3FFB62.

## M1 update | Blaster loadout

Branch milestone/m1-loadout, version 0.1.1 (3). The player reported completing a round in 0.1.0. This update stays in solo training. The network conditions of that round were not confirmed.

- LoadoutPanel shows the three animated prefabs before camera startup. Test Fire plays the selected sound unless muted. Equip and mid-round swaps persist the choice locally. The HUD button above Reload cycles the models. A swap preserves score, health, energy and any active cooldown. Reload must finish first.
- Striker L and Comet M are original arcade designs inspired by the user's SCAR-L and AKM references. ArcadeShells and ShellMesh bake the 3D meshes. BlasterView animates local kick, recovery and flash. ArcadeSound generates the shot and recharge sounds entirely on-device.
- Unity 6000.7.0f1 created the assets via M1.ps1 Prepare. M1.ps1 EditMode passed 13 tests including the three shot and three reload clips, prefab references and cooldown rules. M1.ps1 PlayMode -Preview passed 3 tests including the live preview, equip, recoil, camera isolation, swap, reload lockout and hold-to-fire. The Editor previews use a synthetic background. See README for the exact PowerShell commands.
- M1.ps1 Build exited 0 with no C# errors. Unity again reported four persistent allocations at Editor shutdown. The Android SDK verified the APK v2 signature. M1.ps1 Install updated the connected Redmi over USB. The local APK is Builds/Android/RealityStrike-M1-loadout.apk (60,148,253 bytes), SHA-256 451BF6EDFC45EF7E0158D9F25E0EC459160C331E7E74B121E750C80D1B99B8A5.

## M1 | Solo training

Branch milestone/m1, Android development version 0.1.0 (2). M0 remains available on milestone/m0. No room or network play is implemented.

| Area | Implementation |
|---|---|
| Menu and HUD | MainMenu and ARGameplay, TrainingMenu, TrainingController, TrainingHud, ScreenUI, PanelShape. uGUI uses Input System pointer events, on-screen buttons and safe areas. |
| Tracking | TrainingCamera controls explicit camera permission and one active source. RearCameraPreview selects a rear WebCamTexture and crops for rotation. AR uses XR Origin, the device pose driver, AR Session, AR Camera Background, horizontal plane manager and center raycast. Both URP renderers include the AR features. |
| Rules | TrainingRound in the engine-independent Domain assembly snapshots TrainingConfig from Assets/_Game/Config/Training.asset. Timers advance only when active. Drone expiry costs game health. |
| Art | Orbit and Sunbeam prefabs, generated mesh assets, StudioShell shader, animated aim feedback and local synthesized audio. Camera pose stays under the platform tracking provider. |
| Tooling | M1.ps1, Scripts/Editor/M1.cs and TrainingSetup.cs set the package version, scene list, models, configuration, AR providers, menu and training scene. Test code lives in Assets/_Game/Tests. |

Use the commands in [README](../README.md) from the project root. The PlayMode tests run a synthetic Editor session with no real camera input. Development Logcat reports mode and rule transitions without identifying or imaging people.

### M1 verification on 16 December 2026

Run each command in PowerShell from the Unity project root.

| Command | Result |
|---|---|
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Prepare | Unity created and saved the scenes, renderer features, assets and prefab references. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 EditMode | 11 passed, 0 failed including eight round logic tests. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 PlayMode -Preview | 2 passed, 0 failed. Preview images are in Logs/M1-Menu.png and Logs/M1-Round.png. The gray field in Round is a simulated camera surface. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Build | Exit 0. ARM64 APK, API 26 minimum and API 36 target. Android SDK apksigner verified the v2 signature. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Install | Updated M0 via USB, launched and confirmed the menu and rear camera on Redmi A5. See [device results](DeviceTestMatrix.md). |

The tests caught a missing CanvasRenderer on custom controls and now verify touch routing, help, restart after reload, energy display, health depletion, replay, exit and the Editor AR preview path. Physical plane tracking requires another device. No iOS build or camera denial test was performed.

The local APK is Builds/Android/RealityStrike-M1-dev.apk, 65,025,186 bytes. SHA-256 A31C14FABD0D7128250E4B0AB2FFFC65DC6733249DFBF5CF3049B563A60733DB.

The M1 gate remains open. Camera training started and scored on the Redmi, including the AR fallback. A complete round with no network through results and replay has not been verified on the phone. Tracked floor placement has not been tested on supported hardware. M2 has not started.

Unity reported the existing four persistent allocations on batch shutdown and a deprecation warning for the development logging symbol (UAC0009). Neither stopped compilation. No sustained memory, FPS or thermal test has been performed.

## M0 | Android setup (archived on milestone/m0)

The original Get Started project is preserved at 97b5979 on main. Development branch is milestone/m0. Unity 6000.7.0f1 uses the installed Android Build Support, SDK, NDK and OpenJDK modules.

- Packages/manifest.json and packages-lock.json resolve AR Foundation, ARCore and ARKit 6.7.1, XR Management 6.0.0, Netcode for GameObjects 3.3.0, Transport 6.7.0, URP 17.7.0, Input System 6.7.0, uGUI 2.7.0 and Test Framework 1.9.0. Removed the template preview AI assistant. Engine and package versions are recorded in source control.
- Assets/_Game contains application and presentation code, assembly boundaries, seven scenes, Launch prefab, XR manager configuration, tests and the Editor generator. Assets/XR contains provider settings. The Editor generated default Netcode assets. No network session starts.
- ProjectSettings contains the shared scene list and mobile settings. The template's cloud identifiers were cleared locally and analytics submission disabled. No remote project was modified.
- README.md lists the exact batch commands and installation checks. M0.ps1 uses the installed Editor path. Logs and APKs stay local.

## Verification on 16 December 2026

The first compile identified an ambiguous SafeArea reference. The Editor generator now explicitly imports the project type. Unity compiled the corrected scripts and generated the project assets. The first Android build succeeded.

| Run from project root | Observed result |
|---|---|
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 EditMode | 3 passed, 0 failed |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 PlayMode | 1 passed, 0 failed. Bootstrap reached MainMenu and found the launch text and font. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Install | Passed on Redmi A5, Android 15. The launch screen also passed resume and cold restart checks. |

## Gate

M0 passed on 16 December 2026. The compiled development APK installed and displayed the expected landscape screen on a physical phone. See [device checks](DeviceTestMatrix.md) for test conditions and AR compatibility. Offline relaunch and iOS remain untested. This section records the M0 checkpoint only.

## Final Android artifact

powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Build exited 0. Unity produced Builds/Android/RealityStrike-dev.apk (57,292,968 bytes). Android SDK apksigner verified v2 signing. aapt confirmed com.hksut.realitystrike 0.0.1, min 26, target 36, arm64-v8a. The manifest declares CAMERA and INTERNET. M0 does not start a camera or LAN session. The SHA-256 matched before USB installation.

SHA-256 DF5988ABB508ACEB01D837179BE1B89DD58500084B6F6B7B25E9C3DDD6C9BC9E

Unity reported four persistent allocations at batch build shutdown. No allocation stack was supplied. This warning remains untriaged and does not establish a leak on Android. See Logs/M0-Build.log.
