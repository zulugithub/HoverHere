# HoverHere (Unity 6.5) — C# & Editor Instructions

## Environment & Stack
- **Engine:** Unity 6000.5.6f1 (Unity 6.5)
- **Render Pipeline:** Universal Render Pipeline (URP)
- **VR Runtime:** OpenXR (tested with Pimax 8K / OpenComposite at 90 Hz)
- **Main Scene:** `Assets/Scenes/Main.unity`
- **Environments & Skymaps:** `Assets/StreamingAssets/Skymaps/` (`collision_object.obj`, `collision_landing_object.obj`)

## Physics & Native Plugin Boundary (`Helicopter_ODE.cs` & `hoverhere.dll`)
- **Integration Status:** `Helicopter_ODE.cs` is still active in the Unity project and integrates with the native C++20 library `hoverhere.dll` (built from `../HoverHerePhysics/`). Always trace how `Helicopter_ODE.cs` marshals inputs, parameters, and outputs to `hoverhere.dll` before changing physics or struct definitions.
- **Coordinate Conversion Boundary:** `hoverhere.dll` and the ODE kernel are strictly **right-handed** (`O`: `y` up, gravity `-y`; `L`: `x` forward, `y` up, `z` right; quaternions `(w, x, y, z)`). Keep all right-handed ↔ left-handed Unity (`Transform`, `Vector3`, `Quaternion`) conversions isolated at the C# wrapper boundary.
- **Native Plugin Safety:** When `hoverhere.dll` is updated, ensure the compiled DLL and C# bindings (`../HoverHerePhysics/bindings/csharp/`) match the ABI/struct layout used in `Assets/Plugins/` so P/Invoke calls do not corrupt memory or crash the Editor.
- **Thread Safety:** Do not call Unity main-thread-only APIs (`Transform`, `GameObject`, `Debug.Log` inside tight loops) from the physics thread or native callbacks.

## C# & Unity 6.5 Conventions
- **Helicopter Scene Constraint:** Only `Logo600SE_V3` is included in the public repository (`Helicopters_Available` in the scene hierarchy). Do not break references or add missing-asset errors for excluded models.
- **Auto-Generated Parameter UI:** Simulation and helicopter parameters are driven by a unified parameter structure saved to `Application.persistentDataPath`. When adding or renaming parameters, update the structure and schema—do not hardcode duplicate UI widgets.
- **Null Safety:** Avoid C# null-conditional (`?.`) or null-coalescing (`??`) operators on `UnityEngine.Object` subclasses (`Component`, `GameObject`) because they bypass Unity's native destroyed-object checks. Use explicit `if (obj != null)` checks.
- **Performance (90 Hz VR Target):** Avoid `GetComponent`, `FindFirstObjectByType`, `Camera.main`, or heap allocations inside `Update()`, `FixedUpdate()`, or `LateUpdate()`. Cache references in `Awake()` or `Start()`.
- **Unity 6 APIs:** Prefer `Object.FindFirstObjectByType<T>()` / `Object.FindAnyObjectByType<T>()` over deprecated `FindObjectOfType<T>()`, and `Rigidbody.linearVelocity` over deprecated `Rigidbody.velocity`.

## Unity MCP Safety Rules
- **Verify Compilation:** After creating or editing C# scripts, always check the Unity Console via MCP (`read_console`) for compiler errors before editing scenes or entering PlayMode.
- **Scene & Prefab Edits:** Summarize hierarchy or prefab changes before applying large modifications to `Main.unity`, and save the scene (`manage_scene`) once verified.
- **Asset & `.meta` Integrity:** Never manually edit or delete `.meta` files; move, rename, or create assets via Unity MCP tools or inside the Unity Editor so GUID links stay intact.
