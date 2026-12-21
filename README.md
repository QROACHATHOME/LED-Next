# LED-Next

A modern replacement for LEDBlinky: visual arcade panel layout, node-graph LED wiring,
multiple LED boards per PC, and per-game lighting for LaunchBox/BigBox, HyperSpin, RetroFE / CoinOPS,
Attract-Mode, ES-DE, RetroBat, Playnite, PinballX and PinUP Popper.

> **Still in development.** LED-Next is used and tested on one real cabinet (4 players, two PacLED64 boards,
> LaunchBox/BigBox), but it is not finished: expect rough edges and changes, and check
> [`TASKS/00_ACTIVE_PRIORITIES.md`](TASKS/00_ACTIVE_PRIORITIES.md) for what is being worked on.

## Screenshots
**Games:** each game's lights are previewed on your panel (and on the real boards), and can be edited.
![Games tab: Super Street Fighter II lit on the panel](docs/screenshots/games.png)

**Panel:** a visual designer for your control panel. The panel shows what the boards are lighting right now.
![Panel tab: a 4-player panel with trackball](docs/screenshots/panel.png)

**Wiring:** drag each button's red, green and blue to board pins, or let the wiring wizard find them.
![Wiring tab: node graph from buttons to PacLED64 pins](docs/screenshots/wiring.png)

**Boards:** the live output of every pin on every board. Click a pin to find its LED.
![Boards tab: two PacLED64 boards, 64 pins each](docs/screenshots/boards.png)

## What LED-Next improves on LEDBlinky
LED-Next reads LEDBlinky's data, so your existing setup carries over, and then adds:
- **One app for everything.** Panel layout, wiring, game lights, testing and live lighting live in one window,
  not spread across separate configuration tools.
- **See your panel.** A visual panel designer (with your panel photo behind it) and a node-graph wiring editor,
  so you can see which button goes to which pin and colour.
- **A wiring wizard** that lights one pin at a time on the real boards: click the button that lit and the colour it
  showed, and the wiring is built for you.
- **Live preview.** Selecting a game lights it on screen and on the real panel at once, and every edit shows live.
- **Edit lights safely.** Your colour changes per game or per platform are stored apart from the imported data and
  are kept when you re-import LEDBlinky. One click reverts a game to its imported lights.
- **Light many games at once.** Templates, copy and paste of lights (all of them or one button) to the selected games
  (a template can go on every match), and saved smart lists (platform, genre, button count, "6-button fighting games"…).
- **Lights follow your real key bindings:**
  - for **every MAME install** (each one's `ctrlr` file, `default.cfg` and per-game cfg), not just one;
  - for **TeknoParrot** games, from each game's own profile.

  So a racing or flight MAME build that remaps buttons lights the buttons the game really uses.
- **Knows your LaunchBox library.** It reads LaunchBox's games and platforms. Games that LEDBlinky has no data
  for still light from MAME's data or the platform default. You can filter for games recently added to LaunchBox
  or still needing setup. LaunchBox's control-panel pictures show beside each game.
- **Live BigBox lighting.** The plugin sends every selection, platform-wheel move, launch and exit straight
  to LED-Next. Each change is timed in the log, so slow spots are easy to find.
- **Many front ends, set up from one tab.** Besides LaunchBox/BigBox: HyperSpin 2 and 1.x, RetroFE / CoinOPS and
  RocketLauncher (they run LED-Next's LEDBlinky.exe stand-in as they would LEDBlinky), Attract-Mode, ES-DE,
  RetroBat, Playnite and PinballX (LED-Next plugins and scripts, installed with one click), and PinUP Popper.
  See [docs/FRONT_ENDS.md](docs/FRONT_ENDS.md). These are new and not yet tried on a real cabinet.
- **Live emulator lamps.** MAME's network output and Windows messages are both supported (for example, Start blinks
  while a game waits for a coin), and every output a game sends is logged.
- **Several boards, the same order every time.** Boards are found by their board id, not USB order, so unplugging
  one doesn't shuffle your wiring.
- **Works without hardware.** Simulator mode lets you set up and test everything away from the cabinet.
- **Stays out of the way.** It starts in the system tray with LaunchBox/BigBox, and installs to one exe plus your
  settings folder.
- **Read-only towards other tools.** LED-Next never writes to LEDBlinky's or LaunchBox's files. The only exception is
  its own plugin folder inside LaunchBox.

## What it supports
Tested on a 4-player cabinet with two Ultimarc PacLED64 boards, LaunchBox/BigBox 14.1 and LEDBlinky's data.

**LED controllers**
- Ultimarc **PacLED64** (RGB), several boards per PC, identified by board id rather than USB order.
- Ultimarc **I-PAC Ultimate I/O** (96 pins, 32 RGB LEDs): **new and untested on a real board.** Written from
  Ultimarc's documentation; if you have one, please try it with
  [docs/TESTING_ULTIMATE_IO.md](docs/TESTING_ULTIMATE_IO.md) and report back.
- **New and untested on real boards** (written from the makers' documentation; please try them with
  [docs/TESTING_NEW_BOARDS.md](docs/TESTING_NEW_BOARDS.md)):
  - Ultimarc **NanoLED** (60 pins, 20 RGB LEDs) and **PacDrive** (16 outputs, on / off only).
  - **LED-Wiz** (32 outputs), which also covers **Pinscape** in LED-Wiz mode and the LED-Wiz clones. No DLL needed.
  - **LED strips**: addressable RGB LEDs (WS2812 / SK6812) on an Arduino or Teensy with an Adalight sketch, or on
    WLED, over a serial port. Wire single LEDs to buttons (RGB buttons with LEDs inside), or give a run of LEDs to
    one control, for lighting around the cabinet or a lit marquee.
- Ultimarc **ServoStik** (a joystick a servo turns between 4-way and 8-way), **new and untested on a real one**: off
  by default, turned on in the **Boards** tab. When a front end launches a game it turns to the game's ways from
  MAME's machine list (read from the LEDBlinky folder); after the game (and when the front end starts or closes) to
  the front-end setting, 8-way by default. Games MAME doesn't describe get the setting for other games (8-way).
- Add or remove boards in the **Boards** tab.
- **Simulator** mode: everything works with no boards attached.
- Not supported yet: Ultimarc's I-PAC LED and U-HID, Pinscape's own (non LED-Wiz) protocol, WLED over the network.

**Panel and wiring**
- A visual panel designer: buttons, joysticks, trackball, coin and start, with a photo of your panel as a background.
- A node-graph wiring editor and a wiring wizard, which lights each pin in turn so you can find its button.
- A Boards view with a live grid for every pin, plus test patterns.

**Game lighting**
- Imports LEDBlinky's data (controls, colours and input map) and lights each game the way LEDBlinky would. It
  matched LEDBlinky on the real cabinet. It only reads LEDBlinky's files; it never changes them.
- Light inheritance: game → parent → platform → MAME default.
- **MAME fallback for arcade platforms.** On a platform whose games are MAME rom names (Sega Naomi, Atomiswave,
  Model 2/3…), a game LEDBlinky didn't set up gets a copy of MAME's lights for the same rom instead of a blank or
  generic platform default. Games you've edited are left alone.
- Per-game and per-platform colour overrides, templates, bulk copy, and saved smart lists. Besides the colour
  swatches, a colour picker (the "+" swatch) picks any colour and keeps your added colours for next time.
- **Each emulator's own key bindings.** When a game's buttons are remapped in the emulator, the lights follow:
  - **MAME:** each install's `ctrlr` file, `default.cfg` and per-game `cfg` (for cabinets with several MAME installs);
  - **TeknoParrot:** each game's user profile (DirectInput and RawInput keyboard bindings).

**Front ends**
- **LaunchBox / BigBox:**
  - LED-Next reads its game library; it only reads it and never changes it.
  - A plugin lights the panel as you browse games, platforms and the BigBox wheel, while a game plays, and when you exit.
  - The plugin starts LED-Next in the system tray.
- LaunchBox pictures ("Arcade - Control Panel", "Arcade - Controls Information") and button-layout banners in
  the Games tab.

**Light shows** (Animations tab, all off by default; tested on the cabinet with BigBox)
- **Idle animation**: after the controls haven't been touched for a set time (default 5 minutes), the panel plays
  one of ten animations (rainbow wave, comet, twinkle, player colours, scanner, ripple, fire, rain…) or a random
  one that changes every so often with a cross-fade, at an adjustable speed. Any key, button, joystick, mouse or trackball ends it and the
  selected game lights again. It never starts while a game is playing, and by default only while LaunchBox / BigBox
  runs. BigBox's own attract mode moving the selection doesn't end it.
- **Follow the sound**: during the idle animation the lights pulse with the music or sound playing on the PC
  (Windows' default speakers; LED-Next only reads Windows' level meter, nothing is recorded). Two animations react
  to the sound themselves: a level meter from the middle out (left/right channel) and a colour flash on each beat.
- **Start-up and shut-down animations** for BigBox (optionally LaunchBox too): e.g. "Sweep on" when BigBox has
  started, then the selected game; "Fade out" of the game's lights when it closes, then all off.
- "Try" buttons play each one on the panel.

**Live lamps from emulators**
- **MAME**, over network output (`output network`) or Windows messages (`output windows`). Lamps are mapped
  through LEDBlinky's `MameOutputs.ini`; for example, the Start lamp blinks while Galaga waits for a coin.
- **Spoken button labels** (Speech tab, off by default): when BigBox launches a game, its button labels are read
  aloud and each button blinks while its label is said. The game's title comes first (bracketed extras such as
  "(World 940223)" left out), with an adjustable pause after it; a game without labels just says its name. Again on
  MAME's pause; a button press or joystick move stops it. Windows' newer voices (Microsoft Mark, David, Zira) are
  listed first and sound better than the old "Desktop" ones. Can copy LEDBlinky's speech settings.
- **Known lamps** (Lamps tab): every output a game reports (lamps, LEDs, recoil…) is kept in the game library
  per emulator and game, with what it lit, its values and when it was last seen. "Not mapped only" lists the ones
  that light nothing yet. This is the one place future lamp triggers will build on.
- **LED-Next's own lamp table** (`lamps.maps` in `cabinet.json`): map any emulator's outputs to panel controls, per
  game or for all games, without editing LEDBlinky's files. For MAME it comes before `MameOutputs.ini`. No editor
  in the app yet.
- **Other emulators' lamps**, told apart by their process (written from each emulator's source, and tested on the
  real cabinet with MAME, Keisho, Odin, Supermodel, TeknoParrot and Flycast):
  - **Flycast** (Naomi/Atomiswave): its "Network Output" setting. Lamps differ per game, so each needs a
    `lamps.maps` row.
  - **TeknoParrot**, through Output Blaster (OutputBlaster.dll in the game folder, "Enable Outputs" in TeknoParrot).
  - **Odin** (Sega Hikaru): `[outputs] network = on` in odin.ini.
  - **Keisho** (Sega Model 1/2/3): Windows or network outputs in its System tab. Uses MameOutputs.ini like MAME.
  - **Supermodel** (`-outputs=win`) and **M2Emulator** (with Output Blaster).
  - Start lamps of TeknoParrot, Odin, Supermodel and Keisho games work without any setup (checked on the cabinet:
    Operation G.H.O.S.T., Brave Firefighters, Scud Race Plus, Daytona USA); other lamps need rows.
  - No lamp outputs at all: pcsx2x6, the Xemu Chihiro fork, Hypseus Singe. Their games keep the front end's lights.

**Other front ends** (new, not yet tried on a cabinet; set up in the **Front ends** tab, see
[docs/FRONT_ENDS.md](docs/FRONT_ENDS.md)): HyperSpin 2 and 1.x, RetroFE / CoinOPS and RocketLauncher (through a
LEDBlinky.exe stand-in: they run it as they would LEDBlinky), Attract-Mode, ES-DE, RetroBat, Playnite, PinballX
(LED-Next plugins and scripts) and PinUP Popper (game start and exit). Not Batocera (Linux) or GameEx.

**Lights from UCR-Next** (new): UCR-Next's *New profile from a game's readme* sends the buttons a game uses; LED-Next
keeps them as a template and lights them for that game when its name matches one game without lights of your own
(see [docs/FRONT_ENDS.md](docs/FRONT_ENDS.md#lights-from-ucr-next)).

**Not yet:** LEDBlinky animations (`.lwax`), BigBox playlists, and lighting by front-end section.

**Needs:** Windows 10 or 11, the .NET 8 Desktop Runtime (or the self-contained build), and, for Ultimarc boards (PacLED64,
Ultimate I/O, NanoLED, PacDrive), Ultimarc's `PacDrive64.dll`, which you supply yourself. LED-Wiz boards and LED
strips need nothing extra.

## Install
**From a release** (no build tools needed): download from the
[Releases page](https://github.com/QROACHATHOME/LED-Next/releases):
- **`LED-Next-x.y.z-win-x64.zip`** (small, needs the
  [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0), x64), **or**
  `LED-Next-x.y.z-win-x64-self-contained.zip` (bigger, needs nothing else).

Both include the LaunchBox/BigBox plugin, for LaunchBox 13 and 14.

Other front ends need nothing more to download: after installing, set them up in LED-Next's **Front ends** tab
([docs/FRONT_ENDS.md](docs/FRONT_ENDS.md)).

Unzip the LED-Next zip, and close LED-Next, LaunchBox and BigBox.
Then double-click **`Install LED-Next.cmd`**.

**From the source code:** the same `Install LED-Next.cmd` in the repository builds LED-Next first (needs the
.NET 8 SDK), and the LaunchBox plugin too.

Either way, LED-Next is installed to `D:\LED-Next` (or `C:\LED-Next` with no D: drive). The installer also
adds a Start menu shortcut and installs the LaunchBox/BigBox plugin, pointed at the installed exe. LaunchBox is
found on any drive: from its Desktop or Start menu shortcuts, else `X:\LaunchBox` or `X:\<folder>\LaunchBox`. If it
isn't found, the installer asks for the folder (press Enter to skip the plugin). The installed
folder holds only:

```
LED-Next.exe      the whole app in one file
LedNextCmd.exe    the command tool other front ends run (LEDBlinky's commands, ES-DE / RetroBat scripts)
front-ends\       LED-Next's PinballX plugin and Playnite extension (installed from the Front ends tab)
LEDBlinky-stand-in\  LedNextCmd.exe named LEDBlinky.exe, for front ends that run LEDBlinky (made by LED-Next)
PacDrive64.dll    Ultimarc's SDK DLL (copied from your current setup; not shipped with LED-Next)
config\           cabinet.json, games.db, window.json (your settings; never overwritten)
logs\             led-next.log
```

Run it again to update: `config\` is kept, and leftovers of an older multi-file install are removed. On the
first install, settings are copied from the repo's Debug build folder; that folder is left untouched.
Options (pass them to the `.cmd` or to `tools\install.ps1`):
- `-InstallDir E:\LED-Next`, `-LaunchBox "F:\Games\LaunchBox"` (skips the search)
- `-From <old folder>`: where to copy the settings from
- `-NoPlugin`, `-NoShortcut`
- `-SelfContained` (source code only): a bigger exe that needs no .NET on that PC
- `-Uninstall`: keeps `config\`; add `-RemoveSettings` to delete it too.

## Making a release
1. Set `<Version>` in `Directory.Build.props`, commit, then tag and push: `git tag v0.2.0` and
   `git push origin main v0.2.0`. GitHub Actions (`.github/workflows/release.yml`) tests, runs
   `build\Build-Release.ps1` and publishes both LED-Next zips, each with the LaunchBox plugin inside.
2. The plugin is built for .NET 8 against a stand-in for LaunchBox's plugin API (`tools\LaunchBoxPluginStubs`), so
   one build loads in LaunchBox 13 (.NET 9) and 14 (.NET 10). On a PC with LaunchBox, `dotnet test` also runs
   `LaunchBoxApiTests`, which checks the stand-in against the installed LaunchBox.

## Build and run (development)
```
dotnet build LedNext.sln
dotnet run --project src/LedNext.App
dotnet test
```

The app starts in **Simulator** mode, so it works without boards attached. Switch to
**Hardware** mode on the cabinet. See `TASKS/00_ACTIVE_PRIORITIES.md` for hardware setup.

Config is stored in `config/cabinet.json` next to the exe; logs in `logs/led-next.log`.
