# Nuclear Option 0.35 port audit

Status: build and offline tests pass; static inventory below records the evidence and its limits. Runtime and prefab hierarchy verification requires the player; no game launch is authorized.

| Target | Status | Action |
| --- | --- | --- |
| SafeEvent subscriptions | Changed | TitleMenu uses AddListener(this, callback) / RemoveListener(this); HudElements uses its type as the static owner. See NuclearOption/SafeEvent.cs, AddListener and RemoveListener. |
| Loadout.weapons | Changed | Standard loadout and pylon reads now use Loadout.mounts[index].WeaponMount. Preset migration and picker audit remain pending. |
| Unity framework references | Changed, awaiting restore | Explicit netstandard facade on net472 failed at BackgroundMedia.cs:122 (ReadOnlySpan). Target changed to netstandard2.1; package sources unchanged. |

Build checkpoint: --no-restore reached compilation, with 36 obsolete API warnings and one ReadOnlySpan error before framework correction. A restore for the new target is required. Full menu, patch, reflection, URP, compatibility, and hierarchy audits remain pending. Tests have not run.

## Earlier verification checkpoint (superseded by final validation below)

- Release compilation with --no-restore, UseSharedCompilation=false and nodeReuse=false: zero errors, one MSB3277 warning. All 36 CS0618 warnings removed using TMP textWrappingMode, Rigidbody.linearVelocity and FindFirstObjectByType.
- Offline tests: PASS, 2010 checks (see .internal/tests-port.log).
- Updated UI Plus output paths in build, install, package scripts and agentic scenarios to netstandard2.1. ArcadeCam paths retain their own target.
- Compression reference conflict: Assembly-CSharp/Mirage request System.IO.Compression 4.2.0.0; netstandard2.1 reference assembly is 4.1.3.0; installed game DLL reports 4.0.0.0. Explicit game reference and AutoUnifyAssemblyReferences did not resolve the warning; experimental changes removed. No warnings suppressed.
- MainMenu.Start now invokes asynchronous StartAsync (decompiled_035/MainMenu.cs:135); shared resource loading moved to NuclearOption.SceneLoading/MainMenuResourceLoader.cs. Existing title layout readiness guards remain to be audited. The log shows background setup on MainMenu but no title layout diagnostics. Root cause not yet established.
- Full patch/reflection/URP audit, preset cargo preservation, title menu correction, hierarchy checklist, and runtime checklist remain incomplete. No game launched or installed.

## Static target inventory (not a completed semantic audit)

| Target | Status | Action |
| --- | --- | --- |
| ArcadeHud.cs: Aircraft.statusDisplay | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: CombatHUD.topRightPanel | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: FlightHud.canvas | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: HUDAppManager.Start | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: StatusDisplay.aircraftBackground | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: StatusDisplay.statusDisplays | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.cs: StatusGauges.irLevelGauge | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Plus.cs: Aircraft.statusDisplay | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Plus.cs: CombatHUD.topRightPanel | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Range.cs: CombatHUD.weaponState | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Thunder.cs: StatusDisplay.failureIndicators | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: RadialMenuMain.aircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: RadialMenuMain.allowedActionsWeapons | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: RadialMenuMain.currentState | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: RadialMenuMain.menuObject | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: RadialMenuMain.selectedAction | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeHud.Wingman.cs: WeaponManager.gunsLinked | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeMessages.cs: ChatManager.GetTextColor | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeMessages.cs: MessageUI.chat | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeMessages.cs: MessageUI.messageBackground | OK (name present; signature review required) | 0.35 source-name inventory |
| ArcadeMessages.cs: MessageUI.messageText | OK (name present; signature review required) | 0.35 source-name inventory |
| BackgroundMusic.cs: MusicManager.currentSource | OK (name present; signature review required) | 0.35 source-name inventory |
| BackgroundMusic.cs: MusicManager.fadeSource | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraChaseState.CheckHUD | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraChaseState.EnterState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraChaseState.LeaveState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraChaseState.UpdateState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraCockpitState.LeaveState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraCockpitState.UpdateState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraOrbitState.LeaveState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraOrbitState.UpdateState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: CameraStateManager.SwitchState | OK (name present; signature review required) | 0.35 source-name inventory |
| ChaseHudPatches.cs: FlightHud.canvas | OK (name present; signature review required) | 0.35 source-name inventory |
| CompactHangarGrid.cs: AircraftSelectionButton.background | OK (name present; signature review required) | 0.35 source-name inventory |
| CompactHangarGrid.Side.cs: AircraftInventoryMenu.hoverText | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarList.cs: AircraftInventoryMenu.listAircraftButtons | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarList.cs: AircraftInventoryMenu.selectedType | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftInventoryMenu.Initialize | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftInventoryMenu.Player_OnReserveNotice | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftInventoryMenu.Refresh | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftSelectionButton.SetHoverText | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftSelectionButton.UpdateOwned | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftSelectionMenu.Initialize | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: AircraftSelectionMenu.Update | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: CameraControlUI.Update | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: CameraSelectionState.MoveCamera | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: ExtraUiInput.Update | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: GameplayUI.Update | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: MessageUI.CheckChatBox | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarPatches.cs: ShowHoverText.showText | OK (name present; signature review required) | 0.35 source-name inventory |
| HangarWheel.cs: ScrollRect.OnScroll | External / inherited | Manual review required |
| HangarWheel.cs: TMP_Dropdown.Show | External / inherited | Manual review required |
| HudCameraAttachmentPatches.cs: FlightHud.EnableCanvas | OK (name present; signature review required) | 0.35 source-name inventory |
| HudCameraAttachmentPatches.cs: HUDAppManager.RefreshSettings | OK (name present; signature review required) | 0.35 source-name inventory |
| HudDiagnostics.cs: CombatHUD.topRightPanel | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElementPositions.cs: CombatHUD.topRightPanel | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElementPositions.cs: ConfigFile.OrphanedEntries | External / inherited | Manual review required |
| HudElementPositions.cs: StatusDisplay.aircraftBackground | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.cs: FlightHud.canvas | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.cs: FlightHud.compass | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.cs: FlightHud.waterline | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.cs: HUDApp.type | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.StockRoll.cs: CombatHUD.weaponState | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.StockRoll.cs: FuelGauge.fuelReading | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.StockRoll.cs: HUDMissileState.hint | OK (name present; signature review required) | 0.35 source-name inventory |
| HudElements.StockRoll.cs: ThrottleGauge.throttleReading | OK (name present; signature review required) | 0.35 source-name inventory |
| HudHide.cs: FlightHud.canvas | OK (name present; signature review required) | 0.35 source-name inventory |
| HudSwitchFrames.cs: DynamicMap.CenterMinimizedMap | OK (name present; signature review required) | 0.35 source-name inventory |
| HudSwitchFrames.cs: DynamicMap.Maximize | OK (name present; signature review required) | 0.35 source-name inventory |
| HudSwitchFrames.cs: DynamicMap.Minimize | OK (name present; signature review required) | 0.35 source-name inventory |
| HudSwitchFrames.cs: FlightHud.EnableCanvas | OK (name present; signature review required) | 0.35 source-name inventory |
| HudSwitchFrames.cs: HUDAppManager.RefreshSettings | OK (name present; signature review required) | 0.35 source-name inventory |
| LiveryPicker.cs: AircraftSelectionMenu.loadoutSelector | OK (name present; signature review required) | 0.35 source-name inventory |
| LoadoutPresetPanel.cs: AircraftSelectionMenu.FlyAircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| LoadoutPresetPanel.cs: LoadoutSelector.AssignAircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| LoadoutPresetPanel.cs: LoadoutSelector.SelectLivery | OK (name present; signature review required) | 0.35 source-name inventory |
| MessagePatches.cs: GameplayUI.GameMessage | OK (name present; signature review required) | 0.35 source-name inventory |
| MessagePatches.cs: MessageManager.HQMessageInternal | OK (name present; signature review required) | 0.35 source-name inventory |
| MessagePatches.cs: MissionMessages.ShowMessgeLocal | OK (name present; signature review required) | 0.35 source-name inventory |
| MinimapZoom.cs: DynamicMap.airbaseIconLookup | OK (name present; signature review required) | 0.35 source-name inventory |
| MinimapZoom.cs: DynamicMap.Maximize | OK (name present; signature review required) | 0.35 source-name inventory |
| MinimapZoom.cs: DynamicMap.Minimize | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: CustomAxis1Gauge.axisSplitPosition | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: CustomAxis1Gauge.idleZone | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: CustomAxis1Gauge.negativeBar | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: CustomAxis1Gauge.positiveBar | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: DuctedFan.idleThresholdNegative | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: DuctedFan.idleThresholdPositive | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherAircraft.cs: DuctedFan.rotorShaft | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherStockHud.cs: CustomAxis1Gauge.aircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherStockHud.cs: HoverIndicator.indicatorLine | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherStockHud.cs: HoverIndicator.indicatorLineTip | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherStockHud.cs: HUDAppManager.aircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| PusherStockHud.cs: HUDAppManager.apps | OK (name present; signature review required) | 0.35 source-name inventory |
| PylonMarkers.cs: AircraftSelectionMenu.infoPanel | OK (name present; signature review required) | 0.35 source-name inventory |
| PylonMarkers.cs: LoadoutSelector.AssignAircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| RewiredActions.cs: InputManager_Base.Awake | External / inherited | Manual review required |
| SettingsTab.cs: SettingsMenu.defaultMenu | OK (name present; signature review required) | 0.35 source-name inventory |
| SettingsTab.cs: SettingsMenu.Start | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: Bearing.bearing | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: CameraStateManager.CheckOriginShift | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: CameraStateManager.LateUpdate | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: CombatHUD.weaponState | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: FlightHud.compass | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: FlightHud.pitchCompassCenter | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: FlightHud.Update | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: FuelGauge.fuelReading | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: ThreatItem.notchIndicator | OK (name present; signature review required) | 0.35 source-name inventory |
| SteadyHud.cs: ThrottleGauge.throttleReading | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.aircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.backgroundTransform | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.fuelLevel | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.liveryDropdown | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.liveryOptions | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: LoadoutSelector.weaponSelectors | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: WeaponSelector.aircraft | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: WeaponSelector.dropdown | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: WeaponSelector.dropdownOptions | OK (name present; signature review required) | 0.35 source-name inventory |
| StockLoadout.cs: WeaponSelector.hardpointSet | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetArrowFix.cs: HUDFunctions.PinToScreenEdge | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenOverlay.cs: FlightHud.canvas | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenOverlay.cs: TacScreen.targetCamDisplay | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenOverlay.cs: TargetCam.cam | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenOverlay.cs: TargetCam.currentMode | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenPatches.cs: TacScreen.Initialize | OK (name present; signature review required) | 0.35 source-name inventory |
| TargetingScreenPatches.cs: TacScreen.OnDestroy | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleBackground.cs: GameManager.SetGameState | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleBackground.cs: MainMenu.Start | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleMenu.cs: MainMenu.firstLoadOverlay | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleMenu.cs: MainMenu.missionsButton | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleMenu.cs: MainMenu.overlayMenuLayer | OK (name present; signature review required) | 0.35 source-name inventory |
| TitleMenu.cs: MainMenu.Start | OK (name present; signature review required) | 0.35 source-name inventory |
| WeaponPicker.cs: AircraftSelectionMenu.weaponImage | OK (name present; signature review required) | 0.35 source-name inventory |
| WeaponPicker.cs: WeaponSelector.hardpointName | OK (name present; signature review required) | 0.35 source-name inventory |
| WeaponPicker.cs: WeaponSelector.OnHover | OK (name present; signature review required) | 0.35 source-name inventory |
| WingmanWheelPatch.cs: RadialMenuMain.CheckAction | OK (name present; signature review required) | 0.35 source-name inventory |

## Prefab hierarchy paths requiring in-game confirmation

- ArcadeHud.cs: `PowerPanel`
- BackgroundDisplay.cs: `Mission Picker/background`
- CompactHangarGrid.cs: `Background`
- CompactHangarGrid.cs: `ExpandButton`
- CompactHangarGrid.cs: `Icon`
- CompactHangarGrid.cs: `Label`
- CompactHangarGrid.cs: `NumberOwned`
- CompactHangarGrid.cs: `NumberSupply`
- CompactHangarGrid.cs: `Square`
- HudElementPositions.cs: `PowerPanel`
- HudElements.StockRoll.cs: `RangeLadder`
- HudSwitchFrames.cs: `UI Plus Backing`
- PylonMarkers.cs: `Center`
- PylonMarkers.cs: `Lining`
- SettingsTab.cs: `UIPlusTab`
- TitleMenu.cs: `ConfirmLeave`
- TitleMenu.cs: `Container`
- TitleMenu.cs: `ExitButton`
- TitleMenu.cs: `HintPanel`
- TitleMenu.cs: `LeftPanel/ExitButton`
- TitleMenu.cs: `LeftPanel`
- TitleMenu.cs: `MenuButtonsPanel`
- TitleMenu.cs: `NewLogo`
- TitleMenu.cs: `NewsPanel`
- TitleMenu.cs: `playerNameInput`
- TitleMenu.cs: `VersionNumber`

| Kill feed generated RPC | Changed | MessageManager.UserCode_RpcKillMessage now has four parameters (PersistentID, PersistentID, KillType, KillCause). Updated dynamic target filter; existing prefix consumes first three. |
| Preset JSON | OK | Custom DataContract retains weapons string[] / fuel / livery keys; named and lastUsed are unchanged. Game Loadout mounts are read only at stock adapter boundary, so old preset files require no schema migration. |
| Title startup | Changed | Added recovery attachment from live MainMenu when Start ran before patching; retains layout-mod conflict guard. New engineUpdatePanel joins modal blocking. Startup ordering hypothesis requires runtime confirmation. |
| Reference resolution | Changed | Build-time binding redirects resolve SDK/game assembly identity conflicts, with AutoUnifyAssemblyReferences=false. Zero warnings without suppression; no additional DLL dependencies shipped. |
| MissionSpeaker | OK | Pure string parser; no game targets. |
| HudPresentation | OK | Uses Unity transform/RectTransform APIs; source compiles against Unity 6. |
| Steady HUD | OK statically | CameraStateManager LateUpdate/CheckOriginShift and held update callbacks remain present; runtime timing validation pending. |


## Feature review and runtime acceptance

| Target | Status | Action |
| --- | --- | --- |
| HUD styles / layout editor / HudPresentation | OK statically | Game member inventory present; Unity 6 API replacements compile. Test every style, dragging, saved layouts, resets, respawn, aircraft changes and resolution changes. |
| Chase / cockpit / orbit HUD | OK statically | CheckHUD, EnterState, LeaveState, UpdateState, SwitchState targets retained; verify transitions, map maximize, HUD hide and weapon camera. |
| Steady HUD | OK statically | FlightHud.Update, FuelGauge.UpdateFuelGauge, ThrottleGauge.UpdateThrottleDisplay, ThreatItem.AlignNotchIndicator, Bearing.Refresh, CombatHUD.LateUpdate, ObjectiveOverlayManager.Update, AirbaseOverlay.LateUpdate and RadarWarning.Update retained; check camera final-pose timing in game. |
| Map / minimap zoom | OK statically | DynamicMap target/member names retained. airbaseIconLookup initializer capacity changed, type unchanged. Verify scrolling, cockpit, maximize/minimize and competing map mods. |
| Targeting screen | OK statically | TacScreen.Initialize/OnDestroy and reflected state retained. Verify feeds, aircraft/weapon camera transitions and teardown. |
| Subtitles / callouts | OK statically | Chat generated RPC prefix matching survives regenerated hash suffixes. MissionMessages.ShowMessgeLocal and MessageManager.HQMessageInternal remain. GameplayUI.GameMessage retains string and string,float overloads. MissionSpeaker is independent of game types. |
| Kill feed | Changed | Four-argument generated RPC target filter repaired; verify kills, deaths, faction/player announcements and filtering. |
| Hangar picker / pylons | Changed | Loadout.mounts replaces weapons; WeaponSelector dropdownOptions remains List<(OptionType,WeaponMount)>; existing dropdown selection continues to use stock spawn logic. UI Plus does not call Hardpoint.SpawnMount directly. Verify empty/blocked slots, weapon categories, cargo slots and availability. |
| Presets / Last used / standard loadouts | Changed adapter, JSON unchanged | Stable mount keys retain old weapons-array format. Verify loading an existing 0.3.1 file, named presets, Last used, fuel/livery and unavailable stores. Newly added cargo contents are not represented in the legacy preset schema; stock UI continues to own cargo configuration. |
| Title styles / Menu side | Changed | Startup attachment recovery handles a missed MainMenu.Start; modal list includes engineUpdatePanel. All styles share the repaired SafeEvent lifecycle. Confirm Bottom bar, Side rail, Minimal corner, both sides, Vanilla restoration and modal input. Static evidence does not establish why the installed 0.3.1 missed title startup. |
| Settings ? UI PLUS | OK statically | SettingsMenu.Start/defaultMenu and SettingsMenuButton.MenuPrefab retained; verify title and pause settings, opening/closing and option application. |
| KaceyTronic RWR | External, tolerant | Missing controller/fields and placement methods skip hooks; optional fields nullable, patch failures caught. Check scope/alerts when present and absent. Other mod Unity 6 behavior unverified. |
| NO Missile Indicators | External, tolerant | Plugin/config discovery tolerates missing style/show entries. Verify styles/arcs and restoration with enabled/disabled mod. |
| NoMapOverhaul / NeutralQoL | External, runtime verification | Installed mod behavior and hierarchy cannot be proven from game decompiles. Verify map ownership and fuel overlay coexistence, absent and present. |
| ArcadeCam bridge | External, tolerant | Public bool properties and optional Callout event discovered by name; binding/read/removal exceptions guarded. Verify weapon camera, HUD view and callouts with compatible ArcadeCam, and absence. |
| URP | No direct patch target | No URP type/member patch in UI Plus inventory; game camera/render output still needs visual verification under Unity 6. |
| Role list | Preserved | No visibility setting or role-list logic intentionally changed. Check it remains hidden. |

The table and inventory distinguish source-name presence from runtime compatibility. Serialized prefab structure, third-party assemblies, Harmony installation under Mono, actual rendering, timing, cargo interaction and input ownership require the player checks above. No game was launched; offline tests cannot establish those outcomes.


## Final validation

- powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -SkipRestore: PASS, 0 warnings, 0 errors. SkipRestore uses the previously authorized restore; no network attempted.
- dotnet run --project tests/UIPlus.Tests --no-restore (with local shared compilation/server reuse disabled): PASS, 2010 checks.
- Output: UIPlus/bin/Release/netstandard2.1/UIPlus.dll; only UIPlus.dll is present as a DLL in that output directory.
- Version: 0.4.0. No install, git command, or game launch performed.
- Runtime acceptance remains unverified, including the specific title-menu symptom; recovery is implemented but must be confirmed in game. The source-name inventory is not a proof of patch installation or exhaustive signature semantics.


## PhysicalHUD correction (supersedes the earlier HUD audit)

The initial audit missed NuclearOption.PhysicalHUD. The player confirmed Bottom bar and chase work but cockpit/HUD view draw two instrument sets. RuntimeInitialize/scene lifecycle and HUDModeManager default Physical3D coexist with legacy canvas code; compile success did not establish HUD compatibility.

| Target | Status | Action |
| --- | --- | --- |
| HUDModeManager / PhysicalHUDRoot / HUDOverlayCamera | Changed | LegacyHudMode owns mode selection through SetMode, never edits private state or the renderer/camera. Update and late HUD update retry only on mode mismatch; newly created scene/respawn managers are covered. OnHUDModeChanged subscription is removed at shutdown. Conflicting Physical3D requests while legacy features own the HUD are redirected before ApplyModeState, with one log. SetMode can produce one normal mode-change message, never a per-frame message. |
| Mode ownership | Changed | Replacement style, chase/orbit/HUD-view feature, layout editor, HUD hide, or custom instrument attachment requires LegacyCanvas. Stock with all legacy features off leaves the game mode unchanged, including when ownership is released. A previous forced LegacyCanvas mode is not automatically restored to Physical3D. |
| FlightHud legacy geometry / compass / pitch / waterline | Changed | Attachment restoration guards activation in Physical3D; view and element overrides skip physical mode. Geometry restoration still returns moved elements to their original parent/scale. Render-time HudPresentation cannot replay poses while Physical3D is active. |
| HMD telemetry | Changed | HUDModeManager owns SetTelemetryVisible. Helmet duplicate restoration cannot reactivate saved telemetry in Physical3D. On return to LegacyCanvas cached visibility is restored; custom style then applies its normal suppression. |
| CombatHUD markers / target designator / aircraft actions | OK via stock mode controller | No UI Plus writes to drawUnitMarkers, targetDesignator.enabled or SetAircraftActionsReportVisible. SetMode applies all three together. HUD-view saved behavior/object restoration is guarded against activation in Physical3D. |
| Steady HUD | Changed | ThirdPerson false in Physical3D; physical root/camera update is never held or replayed. Legacy camera synchronization remains active only for legacy views. |
| KaceyTronic RWR / minimap placement | Changed shared gating | HudViews.Showing and CameraAttached reject Physical3D. This disables custom RWR/layout placement and saved-pose replay while stock 3D owns the HUD; map rendering remains stock. No new third-party dependency. |
| Targeting screen | OK via shared gating | TargetingAllowed uses Showing, now false for Physical3D; native cockpit sensor rendering is untouched. |
| Capacitor / weapon panels | OK via shared gating | Custom style UI reads legacy state only while replacement HUD is active; selecting a replacement style first forces legacy mode. Native/Physical3D does not create a second custom instrument set. |
| Stock / no legacy feature | Changed | Physical3D is respected; ShowAll cannot activate instrument groups; saved active-state restoration cannot reactivate legacy nodes. The game is responsible for physical markers and telemetry. |

Evidence: decompiled_035/NuclearOption.PhysicalHUD/HUDModeManager.cs: SetMode, ApplyModeState, Awake, RegisterPhysicalProvider; decompiled_035/FlightHud.cs:133 SetLegacyHUDVisible. Physical rendering lifecycle belongs exclusively to the game.

Player verification: cockpit ? chase ? cockpit ? HUD view ? orbit repeatedly, all styles; verify one ladder and gauge set with stable scale. F8 while custom style is selected must stay legacy with only one override log. Then Stock with chase/orbit/HUD view/custom attachments off: F8 should select Physical3D and show one physical HUD without legacy compass/telemetry/markers. Repeat mission loads, respawns, aircraft changes, maximize/minimize map, targeting screen, capacitor/weapon selection, HMD, actions report and optional RWR. Runtime remains unverified here, per no-game-launch instruction.


PhysicalHUD validation checkpoint: build script -SkipRestore passes with 0 warnings / 0 errors; existing offline suite passes all 2010 checks. No live PhysicalHUD regression test was run; the suite does not instantiate Unity's renderer or HUDModeManager. Further restore not required.

