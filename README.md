# HoverHere, a Free RC Helicopter Simulator

![HoverHere](HoverHere/Assets/Images/SikorskyS61_3.jpg "HoverHere")

HoverHere is a free, open-source simulator for radio-controlled model helicopters, with optional VR. You can use it
to train, and because the code is open you can see how the flight dynamics of a helicopter are modelled. The project
started from two wishes:

* curiosity about how the controller of an RC helicopter works;
* a flight model that feels less artificial and "clean" than the one in other games.

The main model is the author's RC helicopter, the **Mikado LOGO 600 SE V3**. There are about 20 other helicopters,
from RC models to full-size helicopters, and several sceneries (photo skymaps with collision objects).

**Just want to fly?** Download the compiled game for Windows here, no Unity or programming needed:
**<https://c.web.de/@949205153511112756/P_wvdHpRRLWNn-kKtXzr7g>**. Videos of the simulator are on the YouTube channel
**<https://www.youtube.com/@zuluzulu377>**.

**Contents**

1. [Quick overview](#1-quick-overview)
2. [Required software](#2-required-software)
3. [Quick workflows](#3-quick-workflows)
4. [Compile and run the game, step by step](#4-compile-and-run-the-game-step-by-step)
5. [Controls](#5-controls)
6. [Where the game stores its files](#6-where-the-game-stores-its-files)
7. [Modify or create a helicopter](#7-modify-or-create-a-helicopter)
8. [Sceneries](#8-sceneries)
9. [The physics library (C++)](#9-the-physics-library-c)
10. [How it works](#10-how-it-works)
11. [VR mode](#11-vr-mode)
12. [Contributing](#12-contributing)
13. [Credits](#13-credits)
14. [License](#14-license)

---

## 1 Quick overview

| Folder | What is in it |
|---|---|
| [`HoverHere/`](HoverHere) | the Unity project (this is what you open in Unity). Main scene: `Assets/Scenes/Main.unity` |
| [`HoverHerePhysics/`](HoverHerePhysics/README.md) | the flight physics as a C++ library (`hoverhere.dll`); a built copy is already in the Unity project |
| [`HelperFiles/`](HelperFiles) | tools: Blender add-ons, helicopter pack tools and specification, scenery workflow |
| [`WorkflowHelper/`](WorkflowHelper) | double-click files for the common tasks (chapter 3) |

**Helicopters are "packs"**: folders that the game loads when it runs (a 3D model, parameters, textures, sounds,
preview image). They are made in Blender with the exporter add-on. You do **not** need Unity to make a helicopter.

* Only the **LOGO 600 SE V3** pack is in this repository (`HoverHere/Assets/StreamingAssets/Helicopters/Logo600SE_V3/`).
  GitHub limits the size of a repository, so the other helicopters are kept elsewhere.
* Each of the other helicopters has its own repository, `https://github.com/zulugithub/HoverHere-Heli-<Name>`. Each of
  these repositories holds the Blender sources. The finished pack of a helicopter is attached to a *release* of its
  repository.
* The game can **download** these packs itself. To download, hold `H` and pick a greyed-out helicopter.

**Compiled versions** of the game are available for download at
<https://c.web.de/@949205153511112756/P_wvdHpRRLWNn-kKtXzr7g>. You only need to compile it yourself (chapter 4) if
you want to change the code or try the newest state of this repository. Videos: <https://www.youtube.com/@zuluzulu377>.

---

## 2 Required software

Windows 10/11, 64 bit. Linux and macOS are not supported.

| Software | Version | Needed for | Download |
|---|---|---|---|
| **Git** | any recent | getting the code. Install it *before* you open the project, because Unity also needs it to fetch two packages | <https://git-scm.com/downloads/win> |
| **Unity Hub** | latest | installing Unity and opening the project | <https://unity.com/download> |
| **Unity Editor** | **6000.5.6f1** (exactly this version), with the module **Windows Build Support (IL2CPP)** | running and building the game | through Unity Hub (see 4.2) |
| **Visual Studio 2026 Community** | workload **Desktop development with C++** (optional: *Game development with Unity*) | building a stand-alone game (the project uses the IL2CPP backend, which needs the C++ compiler); rebuilding the physics DLL; editing C# code | <https://visualstudio.microsoft.com/downloads/> |
| **Blender** | 5.3.1 | only for making or changing helicopters | <https://www.blender.org/download/> |
| **KTX-Software** | 4.3 or newer | only for making helicopters (compressed textures, strongly recommended) | <https://github.com/KhronosGroup/KTX-Software/releases> (`KTX-Software-<version>-Windows-x64.exe`) |
| **Python** | 3.9 or newer (tick *Add python.exe to PATH*) | only for the helper scripts (releases, physics parameter generator). `5_Export_All_Helicopters.bat` uses the Python of Blender if there is none | <https://www.python.org/downloads/> |
| **7-Zip** | any | only to unpack the `.psd.7z` texture sources of a helicopter repository | <https://www.7-zip.org/> |
| **CMake** | 3.25 or newer | only for rebuilding the physics DLL (Visual Studio's C++ workload already contains it) | <https://cmake.org/download/> |

You only need the first four lines to play the game in the Unity editor and to build it. To see what is already
installed on your PC, double-click `WorkflowHelper\0_Check_Requirements.bat` (chapter 3).

---

## 3 Quick workflows

The folder [`WorkflowHelper/`](WorkflowHelper) contains double-click files for the common tasks. Each one opens a
window, says what it does and what is missing, and waits for a key at the end. They find Unity, Blender, KTX-Software,
7-Zip and Python by themselves.

| I want to … | Double-click | What it does |
|---|---|---|
| check that everything is installed | `0_Check_Requirements.bat` | lists the programs of chapter 2 as *OK* or *MISS* with a download link, and whether the Blender exporter is up to date |
| open the project in Unity | `1_Open_Project_In_Unity.bat` | starts the right Unity version with the project. If that version is missing, Unity Hub offers to install it |
| get or update the helicopter sources | `2_Get_Or_Update_Helicopter_Sources.bat` | clones every helicopter repository `HoverHere-Heli-*` from GitHub into `HoverHere-data` next to the game (chapter 7.2), or updates it with `git pull`. New helicopters are found automatically. Folders with local changes are not touched |
| install or update the Blender exporter | `3_Install_Or_Update_Blender_Addon.bat` | installs the add-on *HoverHere Pack* into Blender, enables it and tells it where the game is. Run it again after every `git pull` (the add-on shows a notice when it is outdated) |
| bring exported helicopters into the game | `4_Copy_Packs_To_Game.bat` | copies every `004_Pack\<Name>` into `HoverHere\Assets\StreamingAssets\Helicopters\`. Not needed after an export in Blender with **Copy to Game** ticked |
| export all helicopters | `5_Export_All_Helicopters.bat` | exports every helicopter with Blender in the background (no Blender window), then copies the packs into the game |
| build the game (`HoverHere.exe`) | `6_Build_Game.bat` | builds the stand-alone game with Unity in the background into `HoverHere\Build\Win` (chapter 4.5). Close Unity first |
| rebuild the physics library | `7_Build_Physics_DLL.bat` | only after changing the C++ code or the parameter schema: regenerates the parameter code, builds and tests `hoverhere.dll` and copies it into the project (chapter 9). Close Unity first |
| find my settings and downloaded helicopters | `8_Open_Game_Data_Folder.bat` | opens the data folder of the game (chapter 6) |
| create a new helicopter | `9_New_Helicopter.bat` | asks for a name and copies an existing helicopter into `HoverHere-data\HoverHere-Heli-<Name>`: the `.blend`, textures, sounds and parameters renamed to the new name, a new information file. Then it can export it into the game and open it in Blender (chapter 7.5) |
| publish helicopters on GitHub (maintainer) | `Publish_Helicopters.bat` | pushes the helicopter repositories, creates the releases with the pack zips and updates the download catalog. Shows every change first and asks before it changes anything on GitHub (chapter 7.6) |

**First time, to work on helicopters:** `0` → `2` → `3` → open a `.blend`, change it, export it (chapter 7.4); the
export copies it into the game. **A new helicopter:** `9` (chapter 7.5).

**Examples (maintainer).** The release tools read the exported pack `004_Pack\<Name>`, so *Copy to Game* is not
needed for publishing. Replace `AH56_Cheyenne` with your helicopter.

* **I changed a helicopter and only want to save the sources on GitHub:**
  `Publish_Helicopters.bat AH56_Cheyenne /reposonly`. It packs changed `.psd` files, commits everything and pushes.
  (By hand: `git add -A`, `git commit -m "…"`, `git push` in `HoverHere-data\HoverHere-Heli-AH56_Cheyenne`; this
  doesn't pack changed `.psd` files.)
* **Players should get the changed helicopter (new release):**
  1. raise `<version>` in `005_Parameter\AH56_Cheyenne_information_file.xml`, for example from `1.0` to `1.1`
     (the game only offers newer versions),
  2. export it again in Blender,
  3. `Publish_Helicopters.bat AH56_Cheyenne`: step 1 pushes the sources, step 2 creates the release `v1.1`, uploads
     the zip and updates `catalog.xml`,
  4. commit and push `catalog.xml` in the game repository (the commands are printed at the end). The games then show
     **Update** for this helicopter.
* **A finished new helicopter (first public repository and release):** check its information file
  (`<version>1.0</version>`), parameter file, preview image and `CREDITS.md`, export it, then
  `Publish_Helicopters.bat RAH66_Comanche /public` (creates the public repository, pushes, creates release `v1.0` and
  the catalog entry) and commit and push `catalog.xml`.

More in chapter 7.6; [specification chapter 10.1](HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md#101-releases)
also describes a release made by hand on the GitHub web page.

**Options.** Run the files from a command prompt to pass options:

```bat
cd /d C:\HoverHere-dev\HoverHere\WorkflowHelper
2_Get_Or_Update_Helicopter_Sources.bat AH56_Cheyenne Bell222     only these helicopters
2_Get_Or_Update_Helicopter_Sources.bat /psd                      also unpack the Photoshop files (needs 7-Zip)
3_Install_Or_Update_Blender_Addon.bat /all                       into every Blender on this PC
3_Install_Or_Update_Blender_Addon.bat "D:\Blender 5.3\blender.exe"   into this Blender
5_Export_All_Helicopters.bat --only BO105 Bell222                only these helicopters
5_Export_All_Helicopters.bat --report                            only check the Blender scenes, write nothing
5_Export_All_Helicopters.bat /nocopy                             export, but don't copy into the game
6_Build_Game.bat /run                                            build, then start the game
6_Build_Game.bat D:\HoverHere-Build /development                 development build into another folder
9_New_Helicopter.bat MyHeli_500 --base Tron5p5 --name "My Heli 500"   new helicopter without questions
Publish_Helicopters.bat MyHeli_500 /public                       only this helicopter, new repository public
```

Every file accepts `/nopause` (no "press a key" at the end, for your own scripts).

**Settings.** If a program is found in the wrong place, set an environment variable (Windows key, type *environment
variables* → *Edit environment variables for your account* → *New*):

| Variable | Meaning | Example |
|---|---|---|
| `HH_DATA` | folder of the helicopter sources | `D:\HoverHere-data` |
| `HH_BLENDER` | the Blender to use | `D:\Blender 5.3\blender.exe` |
| `HH_KTX` | KTX-Software (`ktx.exe` or its folder) | `D:\KTX-Software\bin` |
| `HH_UNITY` | the Unity editor to use | `D:\Unity\6000.5.6f1\Editor\Unity.exe` |
| `HH_CMAKE` | CMake (`cmake.exe` or its folder), only for `7_Build_Physics_DLL.bat` | `D:\CMake\bin` |
| `GITHUB_TOKEN` | a GitHub token, only needed to clone **private** helicopter repositories and to publish (or log in once with the GitHub CLI: `gh auth login`) | |
| `HH_GITHUB_OWNER` | GitHub account of the helicopter repositories (default `zulugithub`) | `myaccount` |
| `HTTPS_PROXY` | proxy for the GitHub helicopter list, if your network needs one | `http://proxy:8080` |

---

## 4 Compile and run the game, step by step

### 4.1 Get the code

1. Create a short working folder, for example `C:\HoverHere-dev` (short paths avoid trouble with Windows' 260-character
   limit).
2. Open a command prompt (Windows key, type `cmd`, Enter) and type:

   ```bat
   cd /d C:\HoverHere-dev
   git clone https://github.com/zulugithub/HoverHere.git
   ```

   The download takes a few minutes. Afterwards you have `C:\HoverHere-dev\HoverHere\`. The Unity project is the
   folder **inside** it: `C:\HoverHere-dev\HoverHere\HoverHere\` (the one that contains `Assets`, `Packages` and
   `ProjectSettings`).

Later, to get the newest version, run `git pull` inside `C:\HoverHere-dev\HoverHere`.

### 4.2 Install Unity and open the project

1. Install and start **Unity Hub**. Sign in with a (free) Unity account and activate a *Personal* licence when it asks.
2. In Unity Hub: **Projects** → **Add** (arrow next to it) → **Add project from disk** → select
   `C:\HoverHere-dev\HoverHere\HoverHere` → **Add Project**.
3. The project appears in the list with a warning that editor version **6000.5.6f1** is missing. Click the warning or
   **Install Editor Version**. In the module list, tick:
   * **Windows Build Support (IL2CPP)**;
   * **Microsoft Visual Studio Community**, if you have no Visual Studio yet. Then, in the *Visual Studio Installer*,
     also tick the workload **Desktop development with C++**.
4. When the editor is installed, click the project in Unity Hub. **The first start takes a long time** (10 to 30
   minutes), because Unity imports every asset and builds the `Library` folder. This happens only once.
   Later you can also start it with `WorkflowHelper\1_Open_Project_In_Unity.bat`.

   If Unity asks about **Safe Mode**, choose *Ignore*. The cause is usually a package that could not be downloaded
   (Git is missing, or there is no internet connection). Fix the cause, then reopen the project.

### 4.3 Run the game in the editor

1. In the **Project** window (bottom), open the folder `Assets/Scenes` and double-click **`Main.unity`**.
2. Press the **Play** button (▶, top middle). The game starts in the *Game* view.
3. On the first start a welcome panel and the transmitter calibration appear. Follow the texts. Without a transmitter,
   gamepad or joystick the **keyboard is the transmitter** (see chapter 5).
4. Press **Play** again to stop.

The physics runs in the native library `hoverhere.dll`. A built copy is part of the repository
(`HoverHere/Assets/Plugins/x86_64/`), so you do not need to compile any C++ for this.

### 4.4 Get more helicopters

At first you only have the LOGO 600 SE V3. There are three ways to get more helicopters:

**a) Download them in the game (easiest).** Hold `H` to open the helicopter selection. Helicopters you don't have yet
are shown greyed out at the end of the list with **Download (size)**. Click one to install it, or click **Download all**
at the top of the list. Installed helicopters get **Update to X** when a newer version has been published. Downloaded
helicopters are stored outside the project (chapter 6), so the editor and every build you make can use them.

**b) Copy the finished packs into the project** (if you have the helicopter repositories and their exported packs,
see chapter 7):

```bat
C:\HoverHere-dev\HoverHere\WorkflowHelper\4_Copy_Packs_To_Game.bat
```

The script copies every `HoverHere-data\HoverHere-Heli-<Name>\004_Pack\<Name>\` into
`HoverHere\Assets\StreamingAssets\Helicopters\<Name>\`. Packs there are *built in*: they become part of every build.
These copies are ignored by Git, so they are never committed.

**c) Drop a pack folder by hand** into `HoverHere\Assets\StreamingAssets\Helicopters\` (built in) or into the download
folder of chapter 6.

You don't have to restart the game after b) or c): each time the helicopter selection opens (hold `H`), the game
scans the pack folders again. New helicopters are added to the list, deleted ones disappear and changed ones are
reloaded.

**Remove a downloaded helicopter:** in the selection, downloaded helicopters have a **Remove** button. Click it, then
click **Confirm** within 4 seconds. Only the downloaded copy is deleted. If the helicopter is also built in, the game
uses the built-in version again. Your parameter files are kept. Built-in helicopters have no Remove button.

The last entry of the list, **Helicopter folders**, shows where the helicopters are. Its buttons open the download
folder and the built-in folder in the Windows Explorer.

### 4.5 Build a stand-alone game (`.exe`)

**The easy way:** close Unity, then double-click `WorkflowHelper\6_Build_Game.bat`. It builds the game in the
background (no Unity window) and shows the elapsed time. After about 5 minutes (longer the first time) the game is
in `HoverHere\HoverHere\Build\Win\HoverHere.exe`. If something fails, it lists the errors and the path of the full
Unity log. The folders `Build` and `Builds` inside the Unity project are ignored by Git.

**Or inside Unity:**

1. In Unity: **File** → **Build Profiles**.
2. Select **Windows** on the left. If it isn't active, click **Switch Platform**. Check that `Scenes/Main` is in the
   scene list and ticked.
3. Click **Build** and choose an empty folder, for example `C:\HoverHere-dev\HoverHere\HoverHere\Build\Win`.
4. Wait. An IL2CPP build takes several minutes (about 5 minutes on a fast PC with all helicopters).

Start `HoverHere.exe` in that folder. To give the game to someone, copy the **whole** build folder. The built-in
helicopters of `StreamingAssets` are inside it. `HelperFiles\InnoSetup\InnoSetup.iss` makes an installer from
`Build\Win`.

### 4.6 If something goes wrong

| Problem | Solution |
|---|---|
| Red message in the game: physics library missing or from another schema | `hoverhere.dll` is missing or doesn't match the C# code. Run `git pull` and make sure `HoverHere/Assets/Plugins/x86_64/hoverhere.dll` exists. If you changed the C++ code, rebuild it (chapter 9) |
| Package errors on the first start (*UnityGLTF*, *unity-mcp*) | Git was not installed or not on `PATH` when Unity started. Install Git, restart Unity Hub and Unity |
| Build fails with *IL2CPP* / *C++ compiler* errors | The Visual Studio workload **Desktop development with C++** is missing (Visual Studio Installer → Modify) |
| `6_Build_Game.bat` fails with a licence error | Start Unity Hub once and sign in, then try again. The background build uses the same Unity licence |
| Unity says the editor version is different | Use exactly **6000.5.6f1**. Other versions may change or break the project |
| My re-exported helicopter doesn't change in the game | A downloaded copy with the same or a newer version wins over the built-in one. Remove the downloaded copy (its **Remove** button in the helicopter selection, chapter 4.4) or raise `<version>` in the information file |
| Sceneries (skymaps) are missing | They are in `HoverHere/Assets/StreamingAssets/Skymaps/`. Check that `git clone` finished without errors |

---

## 5 Controls

Use an RC transmitter connected by USB (or through a USB dongle), a gamepad or a joystick. Calibrate it first with
`C`. If none is connected, the keyboard acts as the transmitter:

| Keyboard transmitter | |
|---|---|
| `E` / `D` | collective up / down (stays where you leave it, like a throttle stick) |
| `S` / `F` | yaw (tail) left / right |
| `Numpad 8` / `5` / `4` / `6` | cyclic: nose down / up, roll left / right |
| `Shift` | full deflection (otherwise half) |
| `M` | motor on / off |

Keys of the game:

| Key | Function |
|---|---|
| `H` short / long | next helicopter (with `Shift`: previous) / helicopter selection, including downloads |
| `S` short / long | next scenery (with `Shift`: previous) / scenery selection (not while the keyboard is the transmitter) |
| `T` | next setup or paint scheme (with `Shift`: previous) |
| `M` | motor on / off |
| `R` | reset the helicopter to its start position |
| `1` `2` `3` | flight bank 1, 2, 3 |
| `O` | parameter menu (physics, controller, graphics, sound...) |
| `C` | transmitter calibration (`Space` goes to the next step) |
| `J` | switch the input device |
| `P` | pause |
| `L` | position lights: off / blinking / on |
| `G` | raise / lower the landing gear |
| `B` | wheel brake (and speed brake) |
| `A` short / long | open / close doors (first / second group) |
| `↑` / `↓` / `←` or `→` | pusher propeller forward / reverse / off (AH-56 Cheyenne); booster on (`↑`) / off (`←` or `→`) (Bell 222 "Airwolf") |
| `I` | information overlay on / off |
| `D` | debug panels (not while the keyboard is the transmitter) |
| `V` | VR on / off |
| `Numpad 5` | re-centre the VR view |
| `F1` | info panel |
| `F5` | main rotor model of the LOGO 600 SE V3: blade element model (BEMT, default) / simplified model |
| `F12` | screenshot (saved in the folder of chapter 6) |
| `Enter` | pie menu |
| `W` | welcome panel |
| `Esc` | close menus / quit dialog |

---

## 6 Where the game stores its files

All user data goes to Unity's *persistentDataPath*:

```
%USERPROFILE%\AppData\LocalLow\HoverHere\HoverHere\
```

(paste this into the address bar of the Windows Explorer, or double-click `WorkflowHelper\8_Open_Game_Data_Folder.bat`).
The editor and every build share this folder.

| Inside | Content |
|---|---|
| `Helicopters\<Name>\` | **downloaded helicopters**. To remove one, use its **Remove** button in the helicopter selection (chapter 4.4) or delete its folder. Its default parameter files stay in `Resources\SavedHelicopterAndTransmitterParametersets\`; they can be deleted, too |
| `HelicopterDownloads\` | download cache (catalog, previews, temporary files). Can be deleted at any time |
| `Resources\SavedHelicopterAndTransmitterParametersets\` | parameter sets saved in the `O` menu, and the default sets of every helicopter |
| `Resources\SavedSceneriesParametersets\` | scenery parameter sets |
| `screenshot_*.png` | screenshots (`F12`) |

Settings such as the selected helicopter are stored in the Windows registry (`HKEY_CURRENT_USER\Software\HoverHere\HoverHere`
for a build, `HKEY_CURRENT_USER\Software\Unity\UnityEditor\HoverHere\HoverHere` for the editor).

If a helicopter exists both as built-in pack and as download, the game uses the one with the newer version (the
downloaded one if the versions are equal).

---

## 7 Modify or create a helicopter

### 7.1 How it works

```
HoverHere-Heli-<Name>\002_3D_Model\<Name>.blend      (Blender model, textures, tagged collections and empties)
HoverHere-Heli-<Name>\003_Audio\                     (sounds)
HoverHere-Heli-<Name>\005_Parameter\                 (information file, physics parameters, preview image)
            │
            │  Blender add-on "HoverHere Pack" → Check Helicopter → Export HoverHere Pack
            ▼
HoverHere-Heli-<Name>\004_Pack\<Name>\               (the pack: .glb, manifest, parameters, textures, sounds)
            │
            │  "Copy to Game" in the exporter (on by default), 4_Copy_Packs_To_Game.bat,
            │  or a GitHub release + download in the game
            ▼
the game loads it at run time, no Unity work needed
```

The rules (collection names, custom properties `hh_*`, setups, lights, effects, sounds, mechanics) are described in:

* [Exporter README](HelperFiles/Blender/io_export_helicopter_pack/README.md): install, buttons, textures, expected folders;
* [Helicopter pack specification](HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md): everything in detail
  (chapter 5: Blender conventions, chapter 7: parameters, chapter 10: repositories and releases).

### 7.2 Set up the helicopter folders (once)

The helicopter repositories are cloned **side by side** into a folder `HoverHere-data` **next to** the game repository.
The `.blend` files link shared parts from `HoverHere-Heli-Common` by relative path, and the copy script looks for
`HoverHere-data` there:

```
C:\HoverHere-dev\
  HoverHere\                       the game (this repository)
  HoverHere-data\
    HoverHere-Heli-Common\         shared parts (e.g. the receiver), always needed
    HoverHere-Heli-BO105\
    HoverHere-Heli-Logo600SE_V3\
    ...
```

**Easiest:** double-click `WorkflowHelper\2_Get_Or_Update_Helicopter_Sources.bat`. It creates `HoverHere-data` and
clones all helicopter repositories into it; run it again later to update them. By hand, for single helicopters:

```bat
mkdir C:\HoverHere-dev\HoverHere-data
cd /d C:\HoverHere-dev\HoverHere-data
git clone https://github.com/zulugithub/HoverHere-Heli-Common.git
git clone https://github.com/zulugithub/HoverHere-Heli-BO105.git
```

Texture sources in Photoshop format are stored packed (`*.psd.7z`, because GitHub refuses files over 100 MB). If you
want to edit them, double-click `unzip_psds.bat` in the helicopter folder, or run
`2_Get_Or_Update_Helicopter_Sources.bat /psd` (needs 7-Zip). Existing `.psd` files are never overwritten.

### 7.3 Install the Blender exporter (once, and again after each update)

1. Double-click `WorkflowHelper\3_Install_Or_Update_Blender_Addon.bat`. It installs the add-on into the Blender that
   opens your `.blend` files (or the newest one), enables it and tells it where the game is (for "Copy to Game").
   Close Blender before, it would undo the update. When this repository brings a newer add-on, the sidebar tab shows
   a red notice: run the file again.

   By hand instead: make a zip file of the folder `HoverHere\HelperFiles\Blender\io_export_helicopter_pack`
   (right-click → *Send to* → *Compressed (zipped) folder*), then in Blender **Edit** → **Preferences** → **Add-ons**
   → arrow at the top right → **Install from Disk** → select the zip file, and tick the add-on. If the game is not
   found automatically, open the add-on's preferences there and set **Game Repository** to the folder of this
   repository.
2. Install **KTX-Software**. The exporter finds it in `C:\Program Files\KTX-Software\bin`. Without it the textures are
   written as PNG/JPEG: that works, but it uses much more video memory.
3. In the 3D viewport press `N`. The sidebar now has a tab **HoverHere**, which also shows whether KTX was found and
   which game folder is used.

### 7.4 Modify an existing helicopter

1. Open `HoverHere-data\HoverHere-Heli-<Name>\002_3D_Model\<Name>.blend` in Blender.
2. Make your changes. New parts must be in the right `*_EXPORT` collection, or they are not exported (specification
   chapter 5.1). For example, body parts go into `FUSELAGE_EXPORT` and main rotor parts into `MAINROTOR_EXPORT`.
3. Sidebar **HoverHere** → **Check Helicopter**. A window lists the errors and warnings; **Open Full Report** shows the
   whole report (it is also in Blender's text block "HoverHere Report"). Fix every *error*; read the *warnings*.
4. **Export HoverHere Pack**. The pack is written to `HoverHere-Heli-<Name>\004_Pack\<Name>\`. With **Copy to Game**
   ticked (the default) it is then copied into the game, below the checkbox you choose where:
   * **Game Project (built in)**: `HoverHere\Assets\StreamingAssets\Helicopters\<Name>\`, used by the editor and by
     every new build;
   * **Game Data Folder (like a download)**: `%USERPROFILE%\AppData\LocalLow\HoverHere\HoverHere\Helicopters\<Name>\`,
     also used by an already built game, without rebuilding.

   If the game would use another copy of this helicopter (for example a downloaded one with the same or a newer
   `<version>`), the report says so. The exporter never saves your `.blend`, so save it yourself.
5. Without **Copy to Game**: double-click `WorkflowHelper\4_Copy_Packs_To_Game.bat` (chapter 4.4 b), or copy the
   folder `004_Pack\<Name>` into one of the two folders above yourself.
6. Start the game (or press Play in the editor). Select the helicopter with `H` and test it. If the game is already
   running, just open the selection again (hold `H`): the new or changed pack is loaded without a restart.

Physics and effect values are changed **in the game**: open the `O` menu, change the values and fly. To make them the
helicopter's defaults, copy the values you changed into `005_Parameter\<Name>_parameter_file.xml`. Elements that are
missing there keep their default values. Then export again.

To export all helicopters in one go and copy them into the game (headless Blender, takes a while), double-click
`WorkflowHelper\5_Export_All_Helicopters.bat`, or from a command prompt:

```bat
cd /d C:\HoverHere-dev\HoverHere\WorkflowHelper
5_Export_All_Helicopters.bat
5_Export_All_Helicopters.bat --only BO105 Bell222
```

### 7.5 Create a new helicopter

1. **Choose the name (id)**, for example `MyHeli_500`: letters, digits, `_` and `-`. It is used in all file names and
   in the saved settings, so **never change it later**.
2. **Double-click `WorkflowHelper\9_New_Helicopter.bat`.** It asks for the id, the helicopter to start from, the name
   shown in the game and the author. Good starting points are `Logo600SE_V3` for RC helicopters, or a full-size
   helicopter such as `BO105`. It then creates `HoverHere-data\HoverHere-Heli-MyHeli_500` with
   * the standard files of the template repository
     [HoverHere-Heli-TEMPLATE](https://github.com/zulugithub/HoverHere-Heli-TEMPLATE) (`README.md`, `.gitignore`,
     `001_Documents`, `006_Measurements`) and the `CREDITS.md` and `LICENSE.txt` of the copied helicopter (the copied
     parts keep their licence; Bell206, SA342_Gazelle and AH-1W_Super_Cobra are CC BY-NC-SA, adapt the licence
     section of `README.md` then – the tool warns),
   * a copy of its `.blend`, textures, sounds and parameter files, all renamed from `<Old>_…` to `MyHeli_500_…`
     (`002_3D_Model\MyHeli_500.blend`, `MyHeli_500_Canopy_000_A.png`, `MyHeli_500_motor.wav`, …). Blender points the
     textures of the `.blend` to the renamed files in the background,
   * a new `005_Parameter\MyHeli_500_information_file.xml` with the name, the author and today's date.

   At the end it offers to export the new helicopter into the game (it looks like the original until you change it)
   and to open the `.blend` in Blender. If something goes wrong, the new folder is removed again. Photoshop archives
   (`*.psd.7z`) are not copied: run `unzip_psds.bat` in the original folder first if you need the `.psd` files.
   *By hand:* create the folder, copy the files listed above and rename them; the `.blend` file name is the id
   (case-sensitive), then fix the texture paths in Blender (*File → External Data → Report Missing Files*).
3. **Replace the model**, keeping the structure: the copy already contains all collections, rotor empties, blur
   objects, lights and custom properties. Setup textures are named `MyHeli_500_Canopy_<nnn>_<slot>.png` (see the
   exporter README).
4. **Sounds:** replace them in `003_Audio`, named `MyHeli_500_motor.wav`, `MyHeli_500_mainrotor.wav`,
   `MyHeli_500_tailrotor.wav` (and `_servo`, `_propeller`, `_booster` if needed). `.wav` or `.ogg` both work.
5. **Parameters** in `005_Parameter`:
   * `MyHeli_500_information_file.xml`, shown in the helicopter selection; change the `info` text:

     ```xml
     <?xml version="1.0"?>
     <stru_selection_content>
       <name>My Heli 500</name>
       <author>your name</author>
       <date>01.01.2027</date>
       <version>1.0</version>
       <info>A short description.</info>
     </stru_selection_content>
     ```

   * `MyHeli_500_parameter_file.xml`: copied from the helicopter you started from, adapt it (mass, rotor, motor...).
     More sets are possible as `MyHeli_500_parameter_file_<variant>.xml`;
   * `MyHeli_500_preview_image.jpg`: 800 × 450 pixels, replace the copied one.
6. **Licence and credits:** fill in `CREDITS.md` with the origin of every texture, model part and sound that you didn't
   make yourself, and remove the lines of parts you replaced. Only use material whose licence allows it.
7. **Check, export and test** as in 7.4 (steps 3 to 6). Then tune it in the game with the `O` menu.

### 7.6 Publish a helicopter

Publishing a helicopter takes three steps:

1. Push the helicopter repository to GitHub (`HelperFiles/HelicopterPack/create_repositories.py` creates and updates
   these repositories).
2. Attach the pack as a zip to a **release** (`HelperFiles/HelicopterPack/create_releases.py`, or by hand on the GitHub
   web page).
3. Add it to the catalog `HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml`. Every game reads this catalog from
   GitHub and then offers the helicopter for download.

**`WorkflowHelper\Publish_Helicopters.bat`** runs steps 1 to 3 for all helicopters, or only for the ones given as
arguments (`Publish_Helicopters.bat MyHeli_500`). It first warns about packs that are older than their sources
(export them again first), then shows a dry run of every step and asks before it changes anything on GitHub. New
repositories are private unless `/public` is given. At the end it prints the git commands to commit and push the
changed `catalog.xml`. It needs a GitHub token with write access to the account (`gh auth login` or `GITHUB_TOKEN`);
for an account other than `zulugithub` set `HH_GITHUB_OWNER`.

Both ways (script and by hand) are described step by step in
[specification chapter 10.1](HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md#101-releases). Release downloads
only work for **public** repositories.

---

## 8 Sceneries

Sceneries are folders in `HoverHere/Assets/StreamingAssets/Skymaps/`. Each folder holds a skymap, a preview, an
information file, a parameter file and the collision meshes:

* `collision_landing_object.obj`: the ground the skids or wheels touch;
* `collision_object.obj` (optional): obstacles; a blade strike resets the helicopter.

You can change or add sceneries at any time. To make a new one, see
[scenery_creation_workflow.md](HelperFiles/SceneryShooting/scenery_creation_workflow.md) and the Blender add-ons in
`HelperFiles/Blender/io_export_skymap` and `HelperFiles/Blender/io_import_export_heli_x_skymap`.

---

## 9 The physics library (C++)

The flight physics is a C++20 library, `hoverhere.dll`. Its source is in
[HoverHerePhysics](HoverHerePhysics/README.md), and a built Windows x64 copy is committed at
`HoverHere/Assets/Plugins/x86_64/hoverhere.dll`. It needs no extra runtime. **Rebuild it only if you change the C++
code or the parameter schema** `HoverHerePhysics/schema/parameters.yaml`:

1. Install Visual Studio 2026 with **Desktop development with C++** and, for schema changes, Python with PyYAML
   (`py -3 -m pip install pyyaml`).
2. **Close Unity** (it locks the loaded DLL). Then double-click `WorkflowHelper\7_Build_Physics_DLL.bat`. It
   - regenerates the C++/C# parameter code if `parameters.yaml` changed (`schema/tools/generate_params.py`),
   - configures the build folder the first time (`cmake --preset msvc`),
   - builds the Release DLL and runs the unit tests,
   - copies `hoverhere.dll` and the airfoil polars into the Unity project, and lists the changed files.
3. Commit the new `hoverhere.dll` together with the code change and the generated `*.g.cs` files. Otherwise a fresh
   clone runs with an outdated library.

By hand, in `HoverHerePhysics`: `py -3 schema/tools/generate_params.py generate` after a schema change,
`cmake --workflow --preset msvc` the first time, then `build_msvc_release.bat`.

Details, other compilers (GCC/Clang with MSYS2) and the tests are in the
[physics README](HoverHerePhysics/README.md#build-and-test).

---

## 10 How it works

### Physical theories

The physics is mostly based on these documents:

**Helicopter**

* [Unmanned Rotorcraft Systems](https://www.springer.com/de/book/9780857296344), chapter 6: Flight Dynamics Modeling
* [Autonomous Aerobatic Maneuvering of Miniature Helicopters](https://core.ac.uk/download/pdf/4385472.pdf), chapter 3.4: Component forces and moments
* [Modelling and control of a hexarotor UAV](http://liu.diva-portal.org/smash/get/diva2:821251/FULLTEXT01.pdf), chapter 4.2: States, … chapter 4.5: The complete non-linear dynamic model
* [Study of helicopter roll control effectiveness criteria](https://ntrs.nasa.gov/archive/nasa/casi.ntrs.nasa.gov/19870015897.pdf)

**Brushless motor**

* [Modeling of DC Motor](http://ocw.nctu.edu.tw/course/dssi032/DSSI_2.pdf), equation 2-14

**Unity**

* [Solving ODEs in Unity](https://joinerda.github.io/Solving-ODEs-in-Unity/)

### Calculation kernel

The core of the code is the set of ordinary differential equations (ODEs) of a rigid body (see the
[physics README](HoverHerePhysics/README.md)). Using quaternions for the orientation gives thirteen first-order ODEs.
More equations come from:

* the main rotor flapping;
* the rotating parts (brushless motor, shafts and blades);
* the flybarless, gyro and governor controllers.

In total there are more than 30 coupled ODEs. They are solved with an explicit Runge–Kutta method, which keeps the
quaternion norm close enough to one. The kernel runs in its own thread at a high update rate.

The rigid body equations are fairly simple. The hard parts are describing the flight dynamics well enough for a
real-time application, and finding the right model parameters.

The physics uses a **right-handed** coordinate system, whereas Unity uses a left-handed one. Every transfer between
the two needs care.

### Collisions

* **Landing:** a contact detection routine checks the skids or wheels (points) against the triangles of
  `collision_landing_object.obj` and computes the contact forces and torques. Axis-aligned bounding boxes (AABB) speed
  up the search. Every contact point has a second point close to it, so that the helicopter can't fall through gaps in
  a concave mesh.
* **Blade strikes:** a collision between the blades and `collision_object.obj` resets the helicopter. This uses Unity's
  built-in physics and runs at the frame rate.

### Parameters

All parameters are in one large structure, defined once in `HoverHerePhysics/schema/parameters.yaml`. C++ and C# code
is generated from it. The in-game parameter menu (`O`) builds itself from this structure, so a new parameter needs no
UI work. Settings that aren't physics (graphics, sound, rotor blur) are in `Helicopter_Parameter.cs`. You can save
parameter sets under your own names (chapter 6).

---

## 11 VR mode

Press `V` to switch VR on or off (OpenXR). It was tested with a Pimax 8K (RTX 3080 Ti) at 90 Hz:

* PiTool: native 90 Hz, fixed foveated rendering maximum, smart smoothing on, vertical sync off
* OpenComposite runtime (OpenXR): set to OpenComposite
* PimaxXR runtime v0.4.4: default settings
* OpenXR Toolkit 1.3.2: default settings
* In-game OpenXR Toolkit menu (v1.3.2): turbo mode (experimental) on
* In-game parameters, *Simulation → Graphic Quality VR*: `rotor_disk_complexity` off, `quality_setting_VR` Very High

---

## 12 Contributing

This is the author's first Unity project, so not every detail of the code is the best possible solution. Welcome
contributions include:

* critical reviews;
* better models of the aerodynamics;
* more detailed sensor and flybarless controller models;
* UI design;
* new helicopters and sceneries (chapters 6 and 7).

Please open an issue or a pull request on GitHub.

---

## 13 Credits

Some of the code is based on sources found on the internet. See the links in the source code.

The pilot figure "Claudia" of the full-size helicopters was made with [MakeHuman](http://www.makehumancommunity.org)
(CC0). Her jeans (`punkduck_female_tight_jeans`, [node 391](http://www.makehumancommunity.org/node/391)) and boots
(`punkduck_riding_boots`, [node 1566](http://www.makehumancommunity.org/node/1566)) are by punkduck, her earrings
(`elvs_twisty_hoops1`, [node 1442](http://www.makehumancommunity.org/node/1442)) by Elvaerwyn, all licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Each helicopter pack lists its third-party items in its
`CREDITS.md`.

---

## 14 License

The game is licensed under the GNU General Public License v3 (GPLv3). See [`HoverHere/LICENSE`](HoverHere/LICENSE).

The helicopter repositories (3D models, textures, sounds, parameter files) have their own licence, usually
CC BY-NC 4.0; see the `LICENSE.txt` and `CREDITS.md` of each helicopter.
