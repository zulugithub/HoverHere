# HANDOFF: Unity side of the parameter / physics migration

Written for the next Copilot session, which runs **on a machine with Unity 6000.5.6f1 and the Unity MCP tools** (the first session had no Unity
and could only do what a C++ / .NET toolchain can verify). Delete this file when Gate 3 is finished (`AGENTS.md` files point here).

**Start prompt for the new session:** *"Read HANDOFF_UNITY_MIGRATION.md and AGENTS.md files. Do Step 0, then Gate 1, checking the Unity console after every change. Stop after Gate 1 and report; I will run the smoke test. Do not start Gate 2 before I confirm."*

Goal of the whole migration (decided by the repository owner):

1. The C++ library `hoverhere.dll` (`HoverHerePhysics/`) is the **only** physics. The C# physics is deleted, `use_native_physics` disappears.
2. Physics **parameters are defined once**, in `HoverHerePhysics/schema/parameters.yaml`. No hand written C# parameter classes for physics
   parameters. Parameters that are no physics (camera, sound, sun, sky, graphics, ...) stay in C# (`Helicopter_Parameter.cs`).
3. The parameter UI shows physics parameters straight from the C++ schema (metadata table) and the Unity-only ones from the C# classes.
4. Linux / macOS builds are to be kept in mind (plain C ABI, no Windows-only code in new code), but are not part of this work.

Git: this folder was **not** a repository. A local one was created (never pushed): `8c9bb0d` is the untouched baseline (C# physics + old bridge),
all later commits are the migration work done so far (everything described in part A). `git diff 8c9bb0d` shows exactly what the first session changed.
`HoverHere-master/HoverHere-master/` (nested, ~300 MB) is a stray duplicate of the project; it is excluded locally (`.git/info/exclude`), do not
work in it and do not delete it without asking.

---------------------------------------------------------------------------------------------------------------------------------------

## A. What is done and tested (C++ / schema / C ABI / Unity-free C#)

All of this is verified: `ctest` is green with GCC (MSYS2), MSVC (VS 18) and the .NET checks (13/13 tests, ~205 unit test cases).
(Clang fails in `physics/src/aero/rotor_bemt.cpp` with `-Wdouble-promotion`; that is **pre-existing**, not caused by this work, not fixed.)

| Area | Result |
|---|---|
| XML writer | `io/include/hoverhere/io/param_writer.hpp`, `io/src/param_writer.cpp`. Inverse of the loader: same descriptor tables, full or reduced (only values that differ from defaults), optionally **merged into a base document** (keeps every other element/attribute, updates/appends physics leaves). Calculated parameters are never written. Tested: round trip of *every shipped helicopter and scenery file* (with and without base), shortest round-trip number format, lists shrinking, error cases. |
| C API (ABI **3**, was 2) | `c_api/include/hoverhere/sim_api.h`. New: `hh_params_schema_fingerprint`, `hh_params_struct_size`, `hh_params_init_defaults`, `hh_params_load_xml_text` (overlay, transactional), `hh_params_to_xml_text` (full/reduced/base), `hh_params_update_calculated`, `hh_params_validate`, `hh_sim_set_parameters`, `hh_sim_get_parameters`; `HH_XML_SIMULATION = 2`; `HH_ERROR_BUFFER_TOO_SMALL = 8`. The parameter set is the generated `ModelParams` as raw bytes (3448 bytes, user units, size + fingerprint checked). Tests: `tests/src/test_params_api.cpp` (incl. "struct route and XML route give the same flight, bit for bit"), `tools/headless/src/c_api_check.c` (pure C). |
| Schema | New leaf key `player_pref` (4 parameters: `simulation/physics/timescale`, `simulation/various/V_h`, `U_max`, `stiction_factor`; lint checks it against the C# `save_under_player_prefs`). The C# UI bounds already equal the schema bounds (the `# C#` comments in the yaml are stale history). |
| Generated C# (now written **into the Unity project**, `HoverHere/Assets/Scripting/Native/`) | `ModelParams.g.cs` (blittable struct; group structs are in the nested namespace `HoverHere.Native.ParamGroups` on purpose: `UnityEngine.Physics` clash) and **`ModelParamsMeta.g.cs`** (`ParamMeta` for each of the 229 parameters: Path, Name, Group, XmlPath, Document, Kind, Unit, Doc, Calculated, PlayerPref, Offset, Capacity, Min, Max, Options). `generate_params.py generate/check` handles them; CTest `schema_up_to_date` guards them. The old copy in `bindings/csharp/HoverHere.Native/` is gone; the .NET check projects compile the files from the Unity folder. |
| Unity-free C# (compiles with C# 9 / netstandard2.1, no UnityEngine, tested through P/Invoke against the real DLL by `csharp_interop`) | `HoverHereNative.cs` (ABI 3, `SetParameters` / `GetParameters`), **`HoverHereParams.cs`** (stateless wrapper: `EnsureCompatible`, `Defaults`, `LoadXml`, `ToXml`, `UpdateCalculated`, `Validate`), **`ModelParamsAccess.cs`** (typed get/set of any parameter by `ParamMeta`: components, bool/enum/int, bank, point lists), **`NativeParameterSet.cs`** (the working copy of the physics parameters: `Items(group)`, `Get/Set`, `LoadText/LoadFile`, `ToXml/SaveFile` with base document, `Validate`, `LoadPrefs/SavePref` via `IParameterPrefs`, `ApplyLive(sim)`, `Revision`). |
| Docs | `HoverHerePhysics/README.md` (parameter pipeline, C API), the three `AGENTS.md`. |

Quick API tour (C#, namespace `HoverHere.Native`):

```csharp
HoverHereParams.EnsureCompatible();                 // throws if hoverhere.dll comes from another schema than ModelParams.g.cs
var set = new NativeParameterSet();                 // defaults, calculated parameters filled in
set.LoadText(xmlText, "Logo600SE_V3", HoverHereXmlKind.Helicopter);   // overlay, returns warnings, throws HoverHereException(Parse) on errors
set.LoadFile(scenerypath, HoverHereXmlKind.Scenery);
set.LoadPrefs(new UnityPlayerPrefs());              // you write this 15 line IParameterPrefs adapter (PlayerPrefs.GetFloat/SetFloat)
foreach (ParamMeta m in set.Items("helicopter")) { /* build UI: m.Path, m.Name, m.Unit, m.Doc, m.Kind, m.Options, m.Min/Max, m.Calculated */ }
double r = set.Values.helicopter.mainrotor.R;       // typed read (user units: m, deg, rpm, ...), also for visuals and audio
set.Set(ModelParamsAccess.Find("helicopter/mass_total"), 0, 3.9);     // edit; calculated parameters refresh automatically
bool live = set.ApplyLive(sim, out string msg);     // false: the change needs a new model (single/tandem, main rotor exists, BEMT) -> sim.Reset
string xml = set.ToXml(HoverHereXmlKind.Helicopter, unityPartXml);    // physics merged into the document the C# side wrote for its own parameters
```

Component numbering (`ModelParamsAccess`): scalars 1 component, `Vec3`/`Bank` 3 (x,y,z / bank 1..3), a point list `3 * count`
(use `SetPointCount` first, then `Set` the components). Enums/ints are stored as `int` (`m.Options` for the enum names), bool as byte.

Verify (from `HoverHerePhysics/`; needs Python+PyYAML, .NET SDK, CMake, a compiler):

```powershell
py -3 schema/tools/generate_params.py check                  # generated files (incl. the two Unity files) up to date
cmake --preset msvc ; cmake --build --preset msvc-release -- /m ; ctest --preset msvc-release       # or gcc-msys2 (debug/release)
```

---------------------------------------------------------------------------------------------------------------------------------------

## B. What is left (needs Unity): Gate 1 -> Gate 2 -> Gate 3

Rules of the repository for Unity work (`HoverHere/AGENTS.md`): check the Unity **Console via MCP (`read_console`) after every C# change**; never
hand-edit or delete `.meta` files (delete/move assets in the Editor or through MCP); no `?.`/`??` on `UnityEngine.Object`; no allocations in
Update/FixedUpdate; keep the right-handed <-> left-handed conversion only at the wrapper boundary (`HoverHereCoordinates`).
The 5 new scripts in `Assets/Scripting/Native/` have **no `.meta` yet** (the first session was not allowed to create them): Unity creates them on
import; commit them.

### Step 0 - get a working native plugin

* Build and copy the DLL: `HoverHerePhysics/build_msvc_release.bat` (needs `cmake --preset msvc` once; the bat copies `hoverhere.dll` to
  `HoverHere/Assets/Plugins/x86_64/` and the airfoil polars to `StreamingAssets/AirfoilPolars/`). **`Assets/Plugins` does not exist in this
  checkout**: create `Assets/Plugins/x86_64/` first (in Unity), otherwise the bat's copy step fails.
* An old DLL (ABI 2) is rejected on purpose: `HoverHereSim` throws "ABI version ... expected 3".
* Compile check: the Console must be free of errors after Unity imported the new files. (`unsafe` is enabled in the project settings.)

### Gate 1 - rewire (old C# physics still present but unused), compile after each sub step

1. **One parameter hub.** Create one `NativeParameterSet` (e.g. a field of `Helicopter_Main`, reachable by `UI_Script` and `Helicopter_Rotor`).
   Write `UnityPlayerPrefs : IParameterPrefs` (PlayerPrefs `GetFloat`/`SetFloat`; keys are produced by the set: `__simulation_<name>`, i.e. unchanged).
2. **Bridge (`Native/Helicopter_NativePhysics.cs`)**: replace `LoadLiveParameters` (serializes the C# classes to two temp XML files!) by
   `sim.SetParameters(in set.Values)`; `Initialize` additionally takes the set (it still uses `Helicopter_ODE` for the ground mesh and the initial position until Gate 2); `PushParameters` leaves the physics thread: apply on the
   **main thread** with `set.ApplyLive(sim, out msg)` (take the adapter's `sync` lock around it; the C++ `HelicopterSim` itself is mutex protected). If it
   returns false -> `NeedsRebuild` -> `Native_Physics_Update` builds a new model (already exists). Remove the busy waits
   `while (flag_load_new_parameter_in_ODE_thread == true){}` (`UI_Script.cs` ~l. 679, 1314) and the `par_temp -> par` copy in the physics thread.
   Note: the old bridge never loaded the `simulation` document (V_h, U_max, stiction_factor, timescale edits did not reach the physics); the set
   contains it, so this is fixed automatically.
3. **Reads of physics parameters in non-physics code** -> `set.Values.<path>` (doubles, user units). Counts at baseline (non-ODE files): `Helicopter_Main`
   ~137 `par.` accesses (booster 4, collision 10, governor 2, mainrotor 13, propeller 8, tailrotor 7, transmission 6, mass/sound volume/recorded rpm, ...),
   `Helicopter_Rotor.cs` visualization/audio 35, `UI_Script` ~42 (mixed), `Skybox_Script`/`Bird_*` (almost only Unity-only scenery groups, keep). Replace
   `Update_Calculated_Parameter` uses: `transmission.n_mo2mr / n_mr2tr / n_mr2pr` and `mainrotor.dirLH` are now filled by the library (`set.Values.helicopter.transmission.n_mo2mr`, ...).
4. **Parameter UI.** `UI_Script.cs`: `ParameterObject_To_UIPrefab` (~l. 1451) reflects over C# classes (`stru_bool/int/float/Vector3/Vector3_list/list`) and
   `CreatePrefab_Parameter_Instance` (~l. 1596) builds the prefab per leaf and wires listeners that mutate the `stru_*` object directly. Recommended
   least-risk design: **shadow items.** For every `ParamMeta` of a group build a plain `stru_float`/`stru_int`/`stru_bool`/`stru_list`/`stru_Vector3`/
   `stru_Vector3_list` (`val`, `min`, `max`, `hint = m.Doc`, `unit = m.Unit`, `calculated = m.Calculated`, `str = m.Options`) so that the existing prefab code and
   listeners keep working; change only the signature of `CreatePrefab_Parameter_Instance` from `PropertyInfo prop` to `(string name, Type kind)` (it only uses
   `prop.Name` and `prop.PropertyType`). Write the edits back with a `PushEditsToNative()` that compares item values with `set.Get` and calls `set.Set`
   (call it where today `par_temp` is applied), and `PullFromNative()` after loading/reset. Tabs map 1:1 to the schema groups
   `simulation | scenery | helicopter | tuning` (`NativeParameterSet.Groups`) next to the existing C# objects of the same tab (render Unity-only items first,
   then the native items; `simulation/various` and `helicopter/visual_effects` exist in both worlds - avoid a duplicate headline).
   `show_in_sim` (pin to the in-sim overlay) was stored per leaf in the saved XML; keep a list of pinned paths in the Unity-only part of the file.
5. **Files.** Reading: native overlay (`set.LoadText`) for the physics part, the C# `XmlSerializer` for the Unity-only part (each side ignores the other's elements;
   the C++ loader already ignores the `unity_only` list of the schema). Writing (`IO_Save_Parameter` ~l. 606): serialize the Unity-only object to text,
   `set.ToXml(kind, thatText)` -> file. Same for the scenery file (physics: gravity, weather, ground). The start-up merge in `Helicopter_Main` (~l. 1795-1850: default
   parameter file + each helicopter's reduced file via `Helper.XmlMerging`) is only needed for the Unity-only part now; for physics C++ overlays on defaults.
   **Compatibility is a hard requirement**: shipped reduced files (`Helicopters_Available/*/Resources/*_parameter_file*.xml`) and the users' saved full sets in
   `Application.persistentDataPath` must keep loading (the C++ loader ignores the old `hint/min/max/unit/...` metadata elements; the writer never emits them).
6. **Remove the switch.** Delete `use_native_physics`, the `else` branch with `helicopter_ODE.RK4Step(...)` in `TakeStep`, the fallback text in
   `Native_Physics_Update` ("the C# physics keeps running"). Failing to load the DLL (`Helicopter_NativePhysics.IsLibraryAvailable`) is now a hard, user visible
   error. Keep library name/ABI check in one place (Linux/macOS later). Old scenes contain the stale serialized field; harmless.

**Gate 1 smoke test (you, in the Editor):** project compiles -> `Main` scene, Play with Logo600SE_V3 -> hover is stable and sounds/rotor animation work -> every
parameter tab opens -> edit `mass_total` live (heavier heli sinks without a reset) -> save + reload a parameter set -> change `rotor_systems_configuration` (expect a model rebuild,
no crash) -> ground contact, gear animation, crash detection -> timescale slider -> PlayerPrefs settings survive a restart. Compare a hover/step input against the C++ headless run
(`HoverHerePhysics/run_maneuver.bat`) if something looks off.

### Gate 2 - delete the C# physics (pure deletion; all callers already moved)

**Status: DONE (compiled, Play-mode checked after every sub step; the owner's smoke test is pending) - results in section F.** The text below is the original plan.

Before deleting, run a dangling-symbol scan over `Assets/Scripting` (rg/grep): `x_states`, `x_states_old`, `ODEDebug` (keep the data class if the debug display
still uses it), `par_temp`, `par\.`, `RK4Step`, `Helicopter_Rotor_Physics`, `JohnsonVRS`, `Update_Calculated_Parameter`, `Set_Initial_Conditions`,
`Set_AABB_`, `flag_load_new_parameter_in_ODE_thread`, `Wheels_Status_Variants`, `wheel_*`, `collision_positions_landing_gear_*`.

* **Delete** (in the Editor/MCP, so the `.meta` go with them): `Helicopter_Integrator.cs`; the physics of `Helicopter_ODE.cs`; `Helicopter_Rotor.cs` from
  `Helicopter_Rotor_Physics` (l. ~897) to the end (+ `Helicopter_Rotor_VRS_test_plot.py`); the kinematics `Calculate()` of the two `*_Mechanics.cs`
  (keep the 3D part handling used by `ApplyMechanics`); physics only helpers of `Helicopter_Common.cs` / `Mathd` / `Vector3d` / `Vector2d` (verify unused first).
* **Keep `Helicopter_ODE` as a thin state holder first** (the 440+ references from `Helicopter_Main`, 75 from `UI_Script`, 32 `Helicopter_Rotor`, 29 `Skybox_Script`:
  `x_states[0..36]` (layout written by `Helicopter_NativePhysics.CopyToOde`), `ODEDebug`, wheel/gear fields, `ground_mesh`, flags, sound volumes). Rename / replace by a
  typed state read from `NativeSimOutputs` later, only if wanted (optional Gate 4).
* Scenes: only `Helicopter_Main` is attached in `Main.unity` (all physics classes are plain C# classes): deleting them leaves no "missing script".
* `Helicopter_Parameter.cs`: remove all physics classes, keep the Unity-only ones. Authoritative list = `unity_only:` in `HoverHerePhysics/schema/parameters.yaml`.
  Mixed classes: `stru_simulation` (drop `physics`; `various` keeps `sceneries_file_location` + `refreshRate_VR`; its `get_stru_simulation_settings_from_player_prefs` keeps
  the Unity-only keys), `stru_scenery` (keep camera_height, ambient_sound_volume, initial_position, animals, lighting, skybox, xr), `stru_helicopter` (keep `name`, `visual_effects`),
  `stru_visual_effects` (drop the 4 `landing_gear_main_*` leaves: radius, transition_time_gear, transition_time_bay, mechanism_tilted_forward),
  `stru_transmitter_and_helicopter` (keep `transmitter`, `helicopter`; drop `tuning` and `Update_Calculated_Parameter`).
* Console must stay clean; rerun the Gate 1 smoke test.

### Gate 3 - tooling cleanup (can be done without Unity again, but only after Gate 2)

* Once `Helicopter_Parameter.cs` has no physics classes the CTests `schema_seed_from_csharp` / `schema_matches_csharp` (they compile that file with
  `tools/csharp_reference`) fail by design: remove them (`schema/CMakeLists.txt`), `tools/csharp_reference/`, `lint --seed`, `cpp_only` (and the
  C907/C9xx checks in `schema_lint.py`), `tools/csharp_reference/seed_to_yaml.py` (goes with the directory). **Keep** `tests/data/golden/*.golden.txt` as frozen loader regression data (do not
  regenerate them; they came from the original C# loader).
* Update `README.md` / `AGENTS.md`, delete this file.

---------------------------------------------------------------------------------------------------------------------------------------

## C. Decisions already taken (keep them unless the owner says otherwise)

* Option "B": the physics parameter UI is built from the C++ schema metadata; no hand written C# physics parameter classes remain. Unity-only parameters stay C#.
* Staged delivery of the Unity side (Gate 1 rewire, Gate 2 delete) because nothing could be compiled; the owner accepted the risk of a big change but wants those two gates.
* File format unchanged: one XML per helicopter / scenery with physics and Unity-only elements; old shipped and user files stay valid.
* `ModelParams` is in **user units** (deg, rpm, mm, ...) exactly as the files; the library converts to SI internally. Vectors/angles stay right handed as before.
* `lists`: an empty `<vect3/>` list element means "keep the current list" (legacy rule of the loader, all schema defaults are empty lists, so round trips are exact).
* The 4 `player_pref` physics settings keep the PlayerPrefs key `__simulation_<name>`.

## D. Known issues / notes

* Clang: pre-existing `-Wdouble-promotion` errors in `rotor_bemt.cpp` (lines ~340-386). GCC and MSVC are clean with warnings as errors.
* `build_msvc_release.bat` needs `Assets/Plugins/x86_64/` to exist (see Step 0).
* `HoverHere-master/HoverHere-master/` duplicate folder (not tracked by the local git).
* The old bridge ignored the `simulation` document (see Gate 1 / step 2); behavior of friction/stiction settings may therefore change once they reach the physics: expected.

## E. Gate 1 results (branch `native-params-migration`, nothing pushed)

**Commits:** `3963105` .meta files (Step 0) · `d89fe25` 1.1 hub `native_parameters` + `UnityPlayerPrefs` + `EnsureCompatible` · `a0e4fa0` 1.2 file loads mirrored into the set · `93031c3` 1.3 bridge reads the set, main-thread `ApplyLive`, busy-waits and `use_native_physics`/C# physics branch removed · `93cb355` 1.4 physics reads come from the set · `cf228ab` 1.5b prefab functions take `(name, kind)` · `868b4e2` 1.5a/c shadow items + push of UI edits · `a7c386a` 1.5d saving merges the set into the XML · `a8764a1` on-screen error without `hoverhere.dll`.

**Differs from the handoff**
* Sub-step order: hub, file-load mirror, bridge + switch removal (together, the busy-wait protocol depended on the physics thread), reads, UI.
* `Helicopter_ODE.native_parameters` (set in `Helicopter_Main.Awake`) lets the ODE helpers still in use read the set.
* `NativeRotorGeometry` (`Native/NativeParamExtensions.cs`): `Mainrotor` and `Rotor` are different structs.
* UI: the physics items are no longer drawn from the old classes; `NativeParameterShadow.cs` builds `stru_*` items from the set, `Push` hands edits back. Headlines come from the parameter paths. PlayerPref items are stored by `Push`.
* Pins (`show_in_sim`) of physics items still live in the old C# classes (native writer keeps those sibling elements). 12 schema parameters have no old counterpart and cannot be pinned persistently.
* Start-up `*_default_parameter.xml` are written from the native defaults + the C# Unity-only part (before: old C# defaults).
* Old C# physics classes/code remain, unused (Gate 2). Saved files still hold stale old-class physics values, overwritten by the native writer on save.

**Verified (Editor, script-driven):** compile 0 errors; Play runs, sim steps, no errors; shadow edit of `mass_total` reaches the set and the physics snapshot; timescale reaches PlayerPrefs (`__simulation_timescale`); Save writes edited value + pin and both loaders read it back; all 18 start-up default files, shipped files and the user's saved sets load; C++ ctest 13/13.

**NOT verified:** real clicks/rendering of the parameter UI (layout, headline order and duplicates, overlay); `rotor_systems_configuration` dropdown and rebuild; point-list editing (gear, collision points); gear animation, crash detection, sound/rotor animation; the missing-DLL on-screen message; any player build; Linux/macOS.

**Pins (open decision of Gate 1): decided and done in Gate 2 (2.1), see section F.**

## F. Gate 2 results (branch `native-params-migration`, nothing pushed)

**Commits (in order):** `e784b9c` schema: `pinned_parameters` is Unity-only (+ regenerated files) · `b257185` 2.1 pins list + migration · `613b4f0` 2.2a `Helicopter_Integrator.cs` and the ODE kernels deleted · `9f0bfa9` 2.2b `Helicopter_Rotor_Physics` (+ Johnson VRS) and `Helicopter_Rotor_VRS_test_plot.py` deleted · `01b5730` 2.2c `Calculate()` of the two `*_Mechanics.cs` deleted · `39db7e9` 2.2d `Mathd`/`Vector3d`/`Vector2d` and unused `Helper` functions deleted · `b1d6a61` 2.3 `Helicopter_Parameter.cs` only Unity-only classes · `e6d0215` 2.4 dead-symbol scan · `1c69a4c` EOL fix of `Helicopter_Parameter.cs` (stray CR at EOF).
Net against Gate 1 (`ba2522b`): about 11 700 lines removed in `Assets/Scripting` (`Helicopter_ODE.cs` 3876 -> ~850, `Helicopter_Rotor.cs` 2763 -> 868, `Helicopter_Parameter.cs` 3877 -> 1461, `Helicopter_Common.cs` -661, two mechanics files -594), 6 scripts + `.meta` deleted (`Helicopter_Integrator`, `Mathd`, `Vector2d`, `Vector3d`, `Helicopter_Rotor_VRS_test_plot.py` + their `.meta`).

**Pins.** `<helicopter><pinned_parameters><string>path</string>...` (helicopter file: tabs helicopter + tuning) and `<pinned_parameters>` (scenery file: tabs scenery + simulation), class `stru_helicopter` / `stru_scenery`, always written (also empty). `ParameterPins.cs` reads them; a file **without** the element is migrated once from the old per-leaf `<show_in_sim>` flags via `ParamMeta.XmlPath` (the misspelled element names `direct_feadtrough_*`, `stength_*` map to the right parameter). `NativeParameterShadow` reads/writes the lists. Unity-only items keep their own `show_in_sim`. The native writer keeps stale `<show_in_sim>true</show_in_sim>` of old files, harmless because the element exists after the first save. The simulation tab has no file, so its pins now live in the scenery file (a scenery change replaces them). Both elements are in `unity_only` of the schema (the schema fingerprint changed: `hoverhere.dll` must be rebuilt, see `build_msvc_release.bat`).

**Differs from the plan / things to know**
* `Helicopter_ODE` is a thin state holder (x_states, ODEDebug, wheel/gear fields, `ground_mesh`, flags, sound volumes, `A_OLDnorot`, motor start/stop, wheel brake, `Set_AABB_Skybox_Collision_Landing_Mesh`, `Initial_Position_And_Orientation`, velocity getters). `Set_Initial_Conditions` only writes x_states[0..12] (position/orientation/velocities) and the motor flags; the rest of x_states comes from `Helicopter_NativePhysics.Reset`. The `*_rising_offset` values were never computed in a physics function (`SmoothDamp` in `Helicopter_Main`), nothing had to be moved.
* Removed because nothing read them: `helicopters_aabb`, `Set_AABB_Helicopter_Collision_Points` (+ its call), `Helper.Set_AABB_Helicopter`, `Collision_Point_To_Mesh`, `Point_To_Triangle_Distance`, `contact_info`, ~60 unused private fields of `Helicopter_ODE`, `Update_Calculated_Parameter` and its callers.
* `NativeParameterShadow.BuildLayout`: the Unity-only rows used to hang behind the old physics rows. Those anchors are now data (`UnityOnlyAnchors`, 7 entries). A dump of the layout of the four tabs (path, native/Unity-only, item type) is byte-identical before and after.
* `Helicopter_Rotor - Copy*.cs` (untracked) and `bemt_rotor_test.csv` / `vrs_plot_data.csv` (generated, git-ignored) were left alone.

**Verified (script-driven in the Editor):** compile 0 errors after every sub step; Play mode ~1 min after every sub step, no errors, rotor speed stable, state changes; synthetic old-style files (typo pins, with/without the element, scenery) migrate as expected; round trip XmlSerializer + native writer + native loader without warnings; 27 helicopter + 26 scenery files of the user's persistent folder load with the new classes (2 of them held old pins, migrated); start-up merge (`Helper.XmlMerging` of the shipped reduced file over the default file) works; all 5 tabs build; pin of a physics parameter + a Unity-only item survives save/reload; `mass_total` and `timescale` edits reach the set / PlayerPrefs; 3D mechanics still move (`servo_sigma`); ctest 11/13 (the two expected failures below).

**NOT verified:** real clicks / rendering / headline order of the UI; overlay look; `rotor_systems_configuration` change and rebuild; point-list editing; gear animation and crash detection (by eye); sound; timescale slider by hand; a player build; Linux/macOS. **Observed, not caused by Gate 2:** `Helicopter_ODE.A_OLDnorot` is never written any more (only the deleted C# BEMT code wrote it, so it has been a zero matrix since Gate 1) but `Helicopter_Main` (~l. 4400, BEMT mode, `mainrotor_simplified0_or_BEMT1 == 1`) still uses it for `rotordisk.transform.rotation`: look at the rotor disk in BEMT mode. The free flight without stick input differs from run to run (hover is unstable and timing dependent), so Play-mode runs are no regression test.

**For Gate 3:** `schema_seed_from_csharp` fails and `schema_matches_csharp` is not run (they compile `Helicopter_Parameter.cs`, which has no physics classes any more) - as planned; the other 11 CTests pass (MSVC release). Remove them with `tools/csharp_reference/`, `lint --seed`, `cpp_only`, the C9xx checks; keep `tests/data/golden`.
