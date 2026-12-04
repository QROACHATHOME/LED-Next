# Active priorities

- [x] **Samples out of the public repo** (2026-11-12): `import-samples/ledblinky` and `launchbox` are git-ignored (LEDBlinky's files aren't ours to publish; the LaunchBox files are personal). Tests needing them use `[LedBlinkySamplesFact]` and skip without them. **Dev PC:** pulling deletes your copies; get them back with `git restore --source=4a3a776 -- import-samples/ledblinky import-samples/launchbox`

## Phase 1 — Hardware core
- [x] Solution scaffold, docs
- [x] Core model: panel, wiring, config store
- [x] Lighting engine + test patterns
- [x] PacLED64 driver (PacDrive SDK) + simulator
- [x] WPF app: panel designer, wiring graph, boards view, log
- [x] Cabinet-visit prep: wiring wizard, panel photo background, undo/redo, duplicate/copy/paste, arrow-key nudge
- [x] Default layout includes Coin + joystick per player and a shared trackball (41 controls, 123 of 128 pins)
- [x] **Verify on the arcade machine** (below). Done 2026-11-10; see `TASKS/CABINET_RESULTS.md`
- [x] Replace the default 4-player layout with the real panel layout and wiring (`cabinet/cabinet.json`)
- [x] Main window position saved in `config/window.json` and moved onto the nearest monitor at start
      (dev PC: checked with off-screen and two-monitor positions; cabinet visit 4: restored, correct)

## Phase 3 — Game database
- [x] Game model, logical control names, inheritance resolver (game → parent → platform → MAME)
- [x] LEDBlinky importer: LEDBlinkyControls.xml, Colors.ini, Controls.ini, minimized MAME xml,
      Color-RGB.ini, settings.ini, input map → control map (tested on the real LEDBlinky 8.3 files)
- [x] SQLite library (`config/games.db`), search
- [x] Games tab: import, platform filter, search, live preview on the panel and the boards
- [x] **Verify at the cabinet**: done 2026-11-10 (visit 2). 34 games matched LEDBlinky; `default.cfg` found.
      See CABINET_RESULTS "Visit 2".
- [x] Decided: always-active UI controls (`UI_SELECT`…) light only shared (player 0) buttons. LEDBlinky lit
      P3 button 3 green in every game (it sends Enter); that was a bug, and it now follows the game.
- [x] Visit 3: trackball game (Golden Tee Golf II) and Neo Geo games previewed on the panel; correct
- [x] Editing: per-game / per-platform colour overrides stored apart from imported data
      (Games tab: click a button, pick a colour / Off / #hex, edit "Does"; Revert to imported;
      "Only customized" filter). Kept on re-import. Not part of Ctrl+Z (Revert is the way back).
- [x] Visit 3: edited Fatal Fury 2 in Hardware mode; the real panel followed live
- [x] Bulk assign: Copy all lights / Copy this button, multi-select in the games list (Ctrl/Shift-click,
      Ctrl+A, Ctrl+C / Ctrl+V), Paste to selected or to all search matches (one transaction, confirmation
      with a count), Revert selected
- [x] Named templates (Games tab → Templates): preview, apply to selected / all matches, save the
      lights shown now as a template, delete. Starters: 6-button fighter, Neo Geo 4-button, 3-button,
      2-button, 4-player 3-button, Trackball (seeded once; deleting them sticks)
- [x] Smart lists: saved filters (platform, search, lit/customized, hide clones, buttons min–max,
      players min–max, control type). Starters: 6/4/2-button games, 4-player, trackball, spinner,
      lightgun, my customized games. Button counts and control types are worked out on import
      (re-import an older library to fill them)
- [x] Narrower lists: LaunchBox genre filter + smart list "6-button fighting games"; Templates tab →
      **Try on selected game** shows the result on the panel without saving
- [x] Visit 4: "6-button fighter" on Street Fighter Zero 2 Alpha: kicks (buttons 4-6) are the bottom row on
      the real panel. "6-button fighting games" lists 402 games on the cabinet ("6-button games": 472)
- [ ] Control map editor (today it is rebuilt on import; re-import after re-wiring)
- [x] Platform name mapping LaunchBox ↔ LEDBlinky (`Sega Genesis` ↔ `Sega_Genesis`, `Arcade` → MAME),
      changeable in Games tab → LaunchBox (done in phase 4a)

## Phase 4 — Front ends
### 4a — LaunchBox data (dev PC, done 2026-11-10; written from LaunchBox's documented XML layout)
- [x] Read LaunchBox `Data\Platforms\*.xml` (read only) at start-up and on demand; match each game to an
      LED-Next platform (same name / alias / your mapping / new) and game (ROM file name, then title)
- [x] LaunchBox games missing from the LEDBlinky data are added to the library (platform default until
      set up) and survive LEDBlinky re-imports
- [x] Filters: added to LaunchBox in the last N days (presets or typed), only in LaunchBox, needs setup.
      Smart lists: "New in LaunchBox, needs setup (30 days)", "New in LaunchBox (7 days)",
      "In LaunchBox, needs setup"
- [x] **Verified at the cabinet** (visit 3): 41,633 games, mappings right, recent list confirmed by the
      user; samples in `import-samples/launchbox/` (Arcade.xml too big; Neo Geo MVS instead)
- [x] Cave, ZiNc, Final Burn Neo/Alpha platforms use MAME data (existing libraries upgraded); an emulator
      exe (Emulators.xml + built-in list) is never a rom name; schema log line fixed (schema 5: genre)
- [x] LaunchBox-only games lit from MAME data get MAME's button count / control types / players, so the
      button and control smart lists find them (they were 0 before: Neo Geo MVS, Arcade Clones)
- [x] Visit 4 fixes (cabinet): title matching ignores games added from LaunchBox (an old `mame` row was found
      again by title); stale LaunchBox-only games are removed on each read unless customized; the MAME
      fill-in no longer rewrites games whose MAME row has 0 players on every start

### 4b — Live lighting from LaunchBox / BigBox (needs the arcade machine)
- [x] Brought back (visit 3): `Unbroken.LaunchBox.Plugins.dll` 14.1.0.5; LaunchBox and BigBox run on
      **.NET 10.0.14** (`net10.0` in both runtimeconfig files). Plan the plugin's target framework for that.
- [x] Decided: the LED-Next app owns the boards and listens on the pipe `LedNext.FrontEnd` (same speed
      as a service, less to install). Single instance; `--minimized`; previews paused while minimized
- [x] Built on the dev PC (net8.0 plugin, loads in .NET 10): pipe protocol + client + server, session rules
      (select / launch / exit / closing), game lookup by LaunchBox id, plugin classes (system events, game
      launching, selection poll, BigBox theme element), install script. Checked end to end with a fake
      LaunchBox host calling the real plugin DLL (it started LED-Next, lit by LaunchBox id, launch/exit,
      closing → off); 107 tests
- [x] **Visit 5** (2026-11-10): plugin built against the real 14.1.0.5 DLL (targets `net10.0-windows` there,
      needs the .NET 10 SDK; `net8.0-windows` with the stand-in), installed, and live lighting **works in
      LaunchBox and BigBox**: selection, launch, exit, close → off, all games matched by LaunchBox id
- [x] BigBox selection: the `SelectionChanged` system event + `GetAllSelectedGames()` work in BigBox; the theme
      element is not needed (kept as an option)
- [x] Slight selection lag in LaunchBox (instant in BigBox): LED-Next now logs a `Timing` line per change
      (pipe / wait / lookup / boards), and the engine shows a new source at once instead of at the next frame
      tick (up to 33 ms sooner). Dev PC, fake host: 1–14 ms from the plugin to the boards
- [x] Visit 6: `Timing` shows pipe 0–1 ms, lookup 1–4 ms, **boards ~206 ms**. A direct test found
      **PacLED64 #1 ~20× slower than #2** (198 ms vs 9 ms for 64 LEDs; 6.1 vs 0.3 ms per LED): #1 sits two
      hubs deep on a hub shared with another Ultimarc device. The user felt no lag this time
- [ ] **At the cabinet (no code):** move PacLED64 #1's USB cable to a port on the PC (or #2's hub) and re-run
      the timing test (CABINET_RESULTS visit 6). Per-pin diff writes would not help on the slow board
- [x] Visit 6b: P3 button 3 no longer green in games lit by a platform default; LaunchBox games without
      lights use the same game set up under another emulator in LEDBlinkyControls.xml (80 games:
      TeknoParrot → Model 2 / MAME, Arcade → AAE…). Verified at the panel
- [x] Extra colors.ini (Games → "Extra colors.ini…", config v4): lights MAME games LEDBlinky leaves unlit;
      23 more at the cabinet from a downloaded file
- [x] Button banners (Games → "Button banners…", config v5, schema 7): a folder of "6 button layout" pictures
      (`<rom>.png`) is shown next to the panel, and MAME games without lights of their own light as many
      buttons as their banner uses (596 banners on the dev PC; 226 have no LEDBlinky colours). Only the count is
      used, not the positions
- [x] LaunchBox pictures in the Games tab: the game's "Arcade - Control Panel" and "Arcade - Controls Information"
      images (read only, from the folders in LaunchBox's Platforms.xml), next to the panel; click opens full size.
      Dev PC: checked with a stand-in LaunchBox folder only
- [x] At the cabinet (2026-11-11): LaunchBox's real pictures show for 10-Yard Fight (Arcade), Kizuna Encounter
      (Neo Geo MVS) and 1000 Miglia (Arcade Clones). Most platforms have none; Arcade Clones has ~2,000 of each kind
- [ ] At the cabinet: choose the banners folder, check a few games lit only by the MAME default (e.g. 64th
      Street, Batsugun, Armed Formation) light buttons 1..n. **Skipped 2026-11-11: the banners are not on the
      cabinet** (looked in D:\CoinOPS Collections\collections and D:\LaunchBox, the only places they would be; the
      596 banners seem to be on the dev PC only). Copy them to the cabinet first
- [x] Minimize to the system tray (tray icon: open / exit; the plugin's `--minimized` starts in the tray)
- [x] **Each MAME install's own keys** (built at the cabinet; Downhill Bikers in Mame02XX Race verified at the panel): the cabinet
      has 33 MAME installs; the control map came from `Mame02XX` only. A game now lights by the keys of the
      emulator LaunchBox runs it with (game's own emulator, else the platform default; `launchbox_games.emulator`,
      DB schema 6): `ctrlr` file from mame.ini → `cfg/default.cfg` → `cfg/<rom>.cfg`, each key followed to the
      panel button that sends it (LEDBlinky input map). Only player buttons/start/coin the install sets to a key,
      and that land elsewhere than the cabinet's map, change; a key no button sends = not lit.
      Dry run on the cabinet: Mame02XX Race (19) / Flight (12) remap P1–P2 (button 1 = P1_B4…); mame Current
      Race (133) and Spin (48) swap buttons 7/8; Gun installs and bemani: buttons not on the panel go dark;
      Mame02XX changes only 12 games (their own cfg), mame0251 1. Shown in the Games tab "Lit from …" line and
      the front-end log ("keys of …")
- [x] **TeknoParrot profiles' keys** (built at the cabinet; Virtua Fighter 5 R verified at the panel): LaunchBox
      launches a TeknoParrot game by its profile (`Teknoparrot2024\UserProfiles\<game>.xml`); its keyboard bindings
      (DirectInput `BindName` "Keyboard Button LeftControl", RawInput `KeyboardKey` "ControlKey" on the I-PAC 4X)
      are turned into MAME key codes and applied like a MAME install's keys. Gamepad/wheel/gun/XInput bindings keep
      the cabinet's map. Dry run: 758 LaunchBox games launch a profile, 287 light differently (VF5 R: button 4 =
      P1_B7; Project DIVA: buttons 1/2 swapped…), 8 profiles missing
- [ ] ~15 games not matched because LEDBlinky's title differs ("Virtua Fighter 2.1"…); a manual link or
      looser title rule could cover them
- [ ] BigBox playlists on the wheel (most of the cabinet's wheel: Cinematronics, Gaelco, Taito B System…)
      keep the last lights. Idea: light a playlist from its games' platform (e.g. MAME default)
- [x] BigBox platform wheel lights the highlighted platform's default lights (plugin sends the selected
      platform when no game is selected). Playlists / categories (no platform) keep the current lights
- [x] Visit 6: BigBox's platform wheel lights each platform (IGS PC, Laser Disc, Atomiswave, Naomi, Neo Geo
      MVS…; user: looked right), no flicker between games in a list, back to the wheel shows the platform.
      The **Arcade category** reports "Arcade" and lights the MAME default (user confirmed); the plugin logs
      each wheel change ("Wheel: …")
- [x] The plugin's `started` message is kept while LED-Next starts; the client connects as soon as it listens
      (visit 6: connected ~1 s after LED-Next listened, before any scrolling)
- [x] Live lamps from emulators (dev PC 2026-11-11, config v6): MAME's Windows output messages and network
      output (port 8000; Flycast), mapped by LEDBlinky's MameOutputs.ini, drawn over the game's lights; a Start
      lamp also blinks that player's button 1 (Start/Coin have no LEDs yet). Checked with a fake MAME speaking both
      protocols (written from MAME's source); not yet with real MAME
- [x] **Visit 7**: MAME lamps work on the panel (Galaga, Dig Dug over network; Chase H.Q. over Windows messages).
      28 of 33 mame.ini still `output auto` (no lamps). Supermodel `Outputs = none`. TeknoParrot: no Output Blaster
      installed, no lamps. Flycast sent nothing LED-Next understood
- [x] Flycast's dialect (found in its source): `game = id` instead of `mame_start`, hex values, no stop message.
      Now read (`OutputLineParser`); checked with a fake Flycast
- [ ] Visit 8: Sega Marine Fishing (Flycast) again; note the outputs it reports
- [x] **More emulators' lamps** (2026-11-14, from each emulator's source): emulators are now named by the process
      behind the outputs (`EmulatorNames`, `EmulatorProcess`): Odin, Keisho, TeknoParrot (OutputBlaster.dll loaded),
      Supermodel, Model 2, DemulShooter; unknown exes keep "MAME" / "Flycast". Built-in start lamps per emulator
      (`BuiltInLampMaps`). Flycast rechecked against its source: correct. pcsx2x6, the Xemu Chihiro fork and Hypseus
      Singe send no outputs. Checked with a fake emulator named odin.exe (both protocols) and a fake MAME (unchanged).
      **Behaviour change:** Supermodel and Output Blaster games no longer count as MAME (no MAME control map, rom
      lights or MameOutputs.ini; their built-in start lamps instead)
  - [x] On the cabinet (visit 13): Keisho, Odin, Supermodel, TeknoParrot (Output Blaster) start lamps light; MAME
        unchanged. Fixed: Supermodel / Output Blaster names had bytes after their NUL
  - [ ] Flycast built-in start lamps? Crazy Taxi sends only `lamp7` (meaning unknown; the user saw a button flash
        in Crazy Taxi, though LED-Next mapped nothing)
  - [x] TeknoParrot without OutputBlaster.dll: not needed. The user adds Output Blaster to the other TeknoParrot
        games themselves (visit 13)
- [ ] **Lamps design** (`TASKS/DESIGN_LAMP_STATES.md`): per-emulator adapters → one lifecycle state machine in
      Core (who owns the panel: browsing / launching / playing / playing + lamps) → mapping tables per emulator
      (MameOutputs.ini for MAME, LED-Next's own tables for the others). Do it before adding Flycast/TeknoParrot maps
  - [x] Step 1: `LampLifecycle` (2026-11-13), 10 unit tests, checked with a fake MAME and a fake BigBox
  - [x] Verify step 1 on the cabinet (visit 11: Galaga, Dig Dug quit mid-blink, Chase H.Q.). Games are only ever
        started from BigBox on this cabinet (the user), so the "started by hand" case doesn't need a cabinet check
  - [x] Step 2 (2026-11-13, config v7): emulator name on `Started`; `IOutputMap` with `MameOutputMap`, LED-Next's
        own `lamps.maps` table (`LampMapTable`, before the ini for MAME, the only map for others). Checked with a fake
        Flycast (rows lit P1_START and P1_BUTTON1) and a fake MAME (unchanged)
  - [ ] Verify step 2 on the cabinet (visit 12): Galaga still blinks Start; config upgrades to 7
  - [ ] Step 3: a Flycast row for Sega Marine Fishing, once real Flycast connects
  - [ ] Later: a lamps.maps editor in the UI (today: edit cabinet.json)
- [x] **Games tab: removed "Paste to all N matches"** (the user's request, 2026-11-13). It wasn't useful, and it sat
      between "Paste to selected" and "Revert selected", where it was easy to hit by accident. Instead: filter, Ctrl+A,
      "Paste to selected". The list still stops at 500 games (`ResultLimit`), so a paste onto more takes several
      rounds; that's accepted. Templates keep "Apply to all N matches" (for whole smart lists, e.g. 6-button
      fighting games, 5,000+).
- [x] **Spoken button labels** (the user's request, 2026-11-13, config v8): Speech tab, labels read with a Windows
      voice after a front-end launch and on MAME's pause, each button blinking while said; stops on any control press
      (the user's idea), exit or game end. Checked in the simulator with a fake BigBox (Galaga, 1942, key interrupt)
  - [ ] Verify on the cabinet (visit 12): voice through the cabinet speakers, blink timing, joystick/button interrupt
        (watch for a gamepad whose noisy axis stops the speech at once)
- [ ] After Start/Coin LEDs are wired: re-run the wiring wizard for them; consider turning `lamps.startLampsOnButton1` off
- [x] Idle animation (attract), start-up / shut-down animations for BigBox, sound-reactive idle (2026-11-14,
      Animations tab, config v11, all off). Simulator-checked with a fake BigBox; the sound meter only checked in
      silence on the dev PC
- [x] Known lamps in games.db (`lamp_outputs`, schema 8) + Lamps tab (2026-11-14)
- [ ] Lamp triggers built on the known lamps (e.g. an output starts a show or lights other buttons); move
      `lamps.maps` into the database then
- [x] On the cabinet (visit 14): idle with the panel and a joystick, BigBox's attract mode, sound with BigBox videos.
      Fixed there: the idle show stopped and restarted every few seconds (LastInputClock)
- [ ] Unmapped known lamps show the map source of the table that was searched; show none instead
- [x] PacLED64#2 write failures during shows: refused writes are retried (3 times) before the board pauses
- [ ] Board #2 flickered on a still solid white: fixed by swapping the boards' USB cables (21:5x, visit 14). Check that it
      stays steady, that board #1 doesn't start, and whether the refused writes (about 1 in
      400 during shows) stop
      (15 Nov: board #2 moved off hub 34D1:0609, whose port made every write ~200 ms; a frame now takes 18 ms
      instead of 206 ms. It flashed on the new port until the PC was restarted, then fine.)
      15 Nov, after 2.5 h idle in LaunchBox: on/off again and P2 B1 blinking on steady lights (went away by itself).
      LED-Next now clears the board's own flashing/fades at open and after a refused write. 15 Nov 14:38-17:01: a
      143-min idle show in BigBox, all steady, no refused writes. Leave open for now: if the on/off or blinking
      comes back, check for "cleared the board's own flashing" lines and a refused write before it.
- [x] Games tab colour picker (the + swatch after the colours, config v13 `games.pickerColors`): checked on the
      cabinet that it opens over LED-Next, sets the button, and that added custom colours are there after a restart
- [ ] Animations (`*.lwax`) — phase 5

## Other front ends (2026-11-16) — need testers
- [x] `LedNextCmd.exe` (LEDBlinky's command line + ES-DE / RetroBat script arguments → the pipe), the
      `LEDBlinky-stand-in\LEDBlinky.exe` copy (HyperSpin 2 / 1.x, RetroFE / CoinOPS, RocketLauncher), LED-Next's
      Attract-Mode plugin, ES-DE and RetroBat scripts, Playnite extension, PinballX plugin, PinUP Popper script lines.
      Front ends tab (setup only writes LED-Next's own files), config v15. 308 tests. Checked on the dev PC: each
      command form sent to a running LED-Next (simulator) and matched (snes, a genesis rom from its path, retroarch →
      the list before); release zip; install / update / uninstall into a scratch folder. Start-up / shut-down shows
      now play for every cabinet front end (desktop LaunchBox and Playnite only with the box)
- [ ] First reports from real front ends (none tried yet): HyperSpin 2's commands (does it send 9 / 8?), HyperSpin
      1.x's LEDBlinky setting, RetroFE's emulator names, ES-DE on Windows (scripts folder, browsing while scripts
      run), RetroBat, Attract-Mode (plugin loads? Info.System empty?), Playnite 10 (extension loads), PinballX
      (plugin loads, GameInfo fields), PinUP Popper ([GAMENAME] variable)
- [ ] The user's pinball PC (PinUP Popper / PinballX, no LED controller): try the events in Simulator mode
- [ ] Maybe later: GameEx, Popper's selection (web remote `getcuritem` polling, or its menu script), Pegasus (launch only)

## NanoLED, PacDrive, LED-Wiz, LED strips (2026-11-16) — need online testers
- [x] NanoLED and PacDrive through the PacDrive SDK; LED-Wiz (+ Pinscape in LED-Wiz mode, clones) over HID with no
      DLL; LED strips (Adalight over serial: Arduino / Teensy / WLED) with runs of LEDs that follow one control.
      Config v14. 266 tests. Simulator-checked (add each, strip run lights with Rainbow, wiring graph); hardware
      mode checked without boards (no PacDrive DLL, strip on a missing port: warnings only). HID listing checked on
      the dev PC's own HID devices. The user has none of these boards
- [x] Tester guide `docs/TESTING_NEW_BOARDS.md` + issue template "Board test report"
- [ ] First reports: NanoLED / PacDrive device lines (PIDs 1481 / 1500 from LEDSpicer), LED-Wiz SBA + PBA on a real
      LED-Wiz and a Pinscape, a strip on an Arduino sketch and on WLED (does the 1 s resend keep WLED in realtime?)
- [ ] Maybe later: WLED over the network (DDP / UDP realtime), Pinscape's own protocol (more than 32 outputs),
      the wiring wizard skipping strip pins in runs

## ServoStik (2026-12-02) — needs an online tester
- [x] Switches every ServoStik 4-way / 8-way through the PacDrive SDK (`PacSetServoStik4Way` / `8Way`, exported by
      the cabinet's DLL; no index), under the engine's output lock. Found by USB product 1700 or SDK type 3 (both
      assumed). Config v16 `hardware.servoStik` (off; frontEndWays 8, otherGamesWays 8). Ways per game from
      LEDBlinkyMinimizedMame.xml (11,666 MAME games here), clones take the parent's; used on MAME and on platforms
      of MAME roms (`GameDatabase.MameRomPlatforms`, 20 here). Switches on a front-end launch only, back on exit /
      front end started / closed; nothing while browsing. Boards tab row. 334 tests
- [x] Cabinet (no ServoStik): BigBox started → 8-way, Pac-Man → 4-way, exit → 8-way, each "no ServoStik found"
- [ ] A report from someone with a ServoStik (docs/TESTING_NEW_BOARDS.md, "ServoStik")
- [ ] Maybe later: a per-game override in the Games tab; games started without a front end (MAME by hand)

## User report (2026-12-03): ServoStik per-game, idle stopping, start-up show timing — not yet installed
- [x] ServoStik: LEDBlinkyControls.xml's joystick type per game (`CONTROL_JOY4WAY`, `JOY2WAY`, `JOYDIAG` → 4;
      `JOY8WAY` → 8) wins over MAME's list (`ControlsJoystickWays`); then MAME's entry for the rom or its parent,
      then MAME's list. Reloaded when either file changes. The user's file had 84 4-way games pasted after MAME's
      `</emulator>` (root-level controlGroups): read as MAME's; the import now warns about them (lights unchanged).
      MAME's list says 8-way for some of their 4-way games (kungfum, tetris), which is what LED-Next set before
- [x] Idle: joysticks / gamepads now count as used only on a button or hat change or an axis moved > 1/4 of its
      range from rest (`JoystickActivity`, HID parsing in `HidDevice`); before, any changed report (analog drift)
      ended the idle show seconds after it started. The log now says what ended it ("input after 5 s: joystick
      VID_xxxx&PID_yyyy"). Guessed cause: their log wasn't seen
- [x] Plugin: "started" is sent at `PluginInitialized` (once per process), so the start-up show plays with BigBox's
      start-up video instead of after it (`BigBoxStartupCompleted` comes after the video)
- [x] Cabinet: 0.2.2 installed; BigBox start, start-up show, idle ended by a button all fine
- [x] The user (0.2.2): ServoStik works; the start-up show plays with the start-up video

## User report 2 (2026-12-04) — after 0.2.2
- [x] After the start-up show, with nothing selected yet (start-up video still playing), the idle show starts at
      once instead of a dark panel for the idle wait (`IdleMonitor.Begin`); the first selection waits for input
- [x] Shut-down "Fade out" / "Sweep off" fade what was shown; from a dark panel that was nothing (also the
      Animations tab's Try with BigBox closed). Now they fade from white when the panel was dark
- [ ] "Idle flashes once and doesn't keep playing": cause unknown; ask for the log line
      "Show: Idle: … ended (input after …: <what>)" (0.2.2 names the input)
- [ ] BigBox screensaver lighting the shown game's buttons: the plugin API has no screensaver event or game
      (only `IsBigBoxInAttractMode`); BigBox.dll has ScreensaverViewModelBase / ShowGameFromScreensaver: would
      need reflection into BigBox internals. LEDBlinky didn't manage it for the user either

## Ultimate I/O (2026-11-14) — needs online testers
- [x] I-PAC Ultimate I/O support from Ultimarc's documentation (`BoardModels`, `UltimarcLedBoard`, Boards tab add /
      remove, LEDBlinky "ULTIMATE" controllers). 96 pins; batch write only for big changes. Simulator-checked (add,
      96 pins, pin walk, remove, undo/redo). The user has no board
- [x] Tester guide `docs/TESTING_ULTIMATE_IO.md` + issue template "Ultimate I/O test report"
- [ ] First tester report: device line (PID / type / mode), pins 1-3 colours, pin walk, flicker/lag, LEDBlinky's
      controller name for the board
- [ ] Open questions for testers: does Pac64SetLEDIntensities take 96 bytes on every firmware? Does board ID 2
      really enumerate as PID 0411? Is per-pin writing fast enough for animations?

## At the arcade machine — suggested order

### 1. Get the boards talking (the driver has never run on real hardware)
1. Get the Ultimarc **PacDrive SDK** and put `PacDrive64.dll` next to `LED-Next.exe`
   (or set `hardware.pacDriveDllPath` in `config/cabinet.json`).
   If only a 32-bit `PacDrive32.dll` is available, build the app with `PlatformTarget=x86`.
2. Tick **Hardware mode**. The log should list both boards as `PacLED64#1` and `PacLED64#2`.
   If both report the same ID, set unique IDs with Ultimarc's tool (or add `Pac64SetDeviceId` support).
3. Boards tab: click pin 1 on each board. Confirm an LED lights on the right board
   (checks 0- vs 1-based port indexing in `PacLed64Board.Write`).
4. Check the log for `Pac64SetLEDIntensities not available` — if it appears, the per-pin fallback
   is in use; confirm it is not visibly slow during Rainbow.

### 2. Lay out the real panel
5. Take a straight-on photo of the panel. Panel tab → **Set photo…**.
6. Drag the default controls onto the photo; Add / Duplicate (Ctrl+D) / Delete to match the real
   panel. The default has, per player, buttons + Start + Coin + joystick (`P1_STICK`…), and one
   `TRACKBALL`. Delete any control that has no LED (e.g. an unlit joystick) so the wizard and
   tests don't expect it; set Kind for anything new (Joystick, Trackball, Spinner, Admin…).
   Pin budget: two PacLED64s = 128 pins = 42 RGB controls.

### 3. Map the wiring with the wizard
7. Panel tab → Wiring wizard → **All boards**, "Start from empty wiring" ticked → Start.
8. For each pin: click the button that lit, press R/G/B (or Enter to accept the suggestion).
   Space skips unused pins, Backspace goes back, Esc finishes. Ctrl+Z afterwards undoes the whole run.
9. Check: **RGB cycle** — every button red, then green, then blue, then white. **Chase** — buttons
   light one at a time in the expected order.
10. Exit the app: all LEDs should go off.

## Gather for Phase 3 (from the arcade machine) — done 2026-11-10
- LEDBlinky 8.3 files are in `import-samples/ledblinky/`; LaunchBox is 14.1
- Still useful next visit: MAME's `cfg/default.cfg` from `D:\CoinOPS Collections\emulators\Mame02XX`
  (copy into `import-samples/mame/`) so the control map can be tested with the real key assignments

## Known limitations
- Panel designer: single selection only (no multi-select / group move yet).
- Graph node positions in the Wiring tab are not part of undo.
- The ComboBoxes use the default light Windows style.
- Game lights: front-end (`frontEnd`) sections, per-emulator input codes, `.lwax` animations and
  LEDBlinky output options (`LightPlayerStartCoin`…) are not imported yet. Non-PacLED64 controllers
  in the input map are skipped.
