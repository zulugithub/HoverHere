# HoverHere (Unity 6.5) — C# & Editor Instructions

## Environment & Stack
- **Engine:** Unity 6000.5.6f1 (Unity 6.5)
- **Render Pipeline:** Universal Render Pipeline (URP)
- **VR Runtime:** OpenXR (tested with Pimax 8K / OpenComposite at 90 Hz)
- **Main Scene:** `Assets/Scenes/Main.unity`
- **Environments & Skymaps:** `Assets/StreamingAssets/Skymaps/` (`collision_object.obj`, `collision_landing_object.obj`)

## Physics & Native Plugin Boundary (`Helicopter_ODE.cs` & `hoverhere.dll`)
- **Integration Status:** the C++20 library `hoverhere.dll` (built from `../HoverHerePhysics/`) is the only physics; the C# physics and `use_native_physics` have been removed. `Helicopter_ODE.cs` is only a thin state holder (native state vector, wheel/gear flags, ground mesh); the bridge to the library is `Assets/Scripting/Native/Helicopter_NativePhysics.cs`. Always trace how the Unity scripts marshal inputs, parameters, and outputs to `hoverhere.dll` (`Assets/Scripting/Native/`) before changing physics or struct definitions.
- **Coordinate Conversion Boundary:** `hoverhere.dll` and the ODE kernel are strictly **right-handed** (`O`: `y` up, gravity `-y`; `L`: `x` forward, `y` up, `z` right; quaternions `(w, x, y, z)`). Keep all right-handed ↔ left-handed Unity (`Transform`, `Vector3`, `Quaternion`) conversions isolated at the C# wrapper boundary.
- **Native Plugin Safety:** When `hoverhere.dll` is updated, ensure the compiled DLL and C# bindings (`../HoverHerePhysics/bindings/csharp/`) match the ABI/struct layout used in `Assets/Plugins/` so P/Invoke calls do not corrupt memory or crash the Editor. A schema change also changes the schema fingerprint (`ModelParams.g.cs` must match the DLL, `HoverHereParams.EnsureCompatible()` checks it): rebuild and copy the DLL together with the regenerated `*.g.cs`, with the Editor closed (it keeps the loaded DLL locked).
- **Thread Safety:** Do not call Unity main-thread-only APIs (`Transform`, `GameObject`, `Debug.Log` inside tight loops) from the physics thread or native callbacks.

## C# & Unity 6.5 Conventions
- **Helicopter Packs:** Every helicopter is a runtime pack loaded with glTFast (`Assets/Scripting/HelicopterPack/`, spec `../HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md`). Only the `Logo600SE_V3` pack (`Assets/StreamingAssets/Helicopters/Logo600SE_V3/`) is in the public repository; other packs are git-ignored copies in `StreamingAssets/Helicopters/` or downloads in `Application.persistentDataPath/Helicopters/`. `Helicopters_Available` in `Main.unity` stays empty (slots are created at start-up); do not add scene helicopter models or `Resources` fallbacks, and keep the code working with only the Logo600SE_V3 pack present.
- **Auto-Generated Parameter UI:** Physics parameters are defined once, in `../HoverHerePhysics/schema/parameters.yaml`; the generated `ModelParams.g.cs` / `ModelParamsMeta.g.cs` in `Assets/Scripting/Native/` and `NativeParameterSet` give the UI everything it needs. Parameters that are no physics stay in `Helicopter_Parameter.cs`. Files are persisted to `Application.persistentDataPath`. When adding or renaming a physics parameter, change the schema and run the generator (`py -3 schema/tools/generate_params.py generate` in `HoverHerePhysics/`)—do not hardcode duplicate UI widgets.
- **Null Safety:** Avoid C# null-conditional (`?.`) or null-coalescing (`??`) operators on `UnityEngine.Object` subclasses (`Component`, `GameObject`) because they bypass Unity's native destroyed-object checks. Use explicit `if (obj != null)` checks.
- **Performance (90 Hz VR Target):** Avoid `GetComponent`, `FindFirstObjectByType`, `Camera.main`, or heap allocations inside `Update()`, `FixedUpdate()`, or `LateUpdate()`. Cache references in `Awake()` or `Start()`.
- **Unity 6 APIs:** Prefer `Object.FindFirstObjectByType<T>()` / `Object.FindAnyObjectByType<T>()` over deprecated `FindObjectOfType<T>()`, and `Rigidbody.linearVelocity` over deprecated `Rigidbody.velocity`.

## Unity MCP Safety Rules
- **Verify Compilation:** After creating or editing C# scripts, always check the Unity Console via MCP (`read_console`) for compiler errors before editing scenes or entering PlayMode.
- **Scene & Prefab Edits:** Summarize hierarchy or prefab changes before applying large modifications to `Main.unity`, and save the scene (`manage_scene`) once verified.
- **Asset & `.meta` Integrity:** Never manually edit or delete `.meta` files; move, rename, or create assets via Unity MCP tools or inside the Unity Editor so GUID links stay intact.
