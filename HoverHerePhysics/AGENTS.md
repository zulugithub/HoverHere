# HoverHerePhysics — C++20 Physics Engine Instructions

## Overview & Build System
- **Language & Standard:** Pure C++20 (`CMAKE_CXX_STANDARD 20`, no compiler extensions) and C11 (`c_api`). Zero Unity Engine dependencies.
- **Build System:** CMake (`3.25...4.0`) + CTest.
- **Formatting:** Strictly follow the repository root `.clang-format` configuration.
- **Key Targets:**
  - `hoverhere_c_api` (`hoverhere.dll` / shared library) — C ABI consumed by Unity.
  - `hoverhere_headless_test` (`tools/headless`) — Headless CLI maneuver runner.
  - `params_check` (`tools/params_check`) — Parameter schema validation tool.
  - `tests` & `bindings/csharp` — Unit tests, headless smoke tests, and C# struct layout verification tests registered with CTest.

## Build & Verification Workflow
Always build and run CTest after modifying physics, schema, or C API code:
```bash
cmake -B build -DHOVERHERE_BUILD_TESTS=ON -DHOVERHERE_BUILD_HEADLESS=ON
cmake --build build --config Release
ctest --test-dir build -C Release --output-on-failure
```
*(Note: Keep `HOVERHERE_BUILD_HEADLESS=ON` whenever `HOVERHERE_BUILD_TESTS=ON`, as the smoke and C# layout tests depend on it.)*

## Core Architectural Rules (CRITICAL)
1. **Physics Integration Status (`Helicopter_ODE.cs` & `hoverhere.dll`):**
   - `HoverHerePhysics/` contains the C++20 physics engine (`hoverhere.dll`, C API in `c_api/`, C# wrapper and generated structs in `HoverHere/Assets/Scripting/Native/`, .NET check projects in `bindings/csharp/`).
   - The Unity project uses `hoverhere.dll` as its only physics: the C# physics and `use_native_physics` have been removed. `HoverHere/Assets/Scripting/Helicopter_ODE.cs` is only a thin state holder (native state vector, wheel/gear flags, ground mesh); the bridge to the library is `HoverHere/Assets/Scripting/Native/Helicopter_NativePhysics.cs`.
   - Before modifying flight physics, check how the Unity scripts and the `hoverhere.dll` bindings interact so neither side gets out of sync.
2. **Right-Handed Coordinate System:** The core flight physics and ODE calculation kernel use a **right-handed** coordinate system, whereas Unity uses a **left-handed** coordinate system. Always verify coordinate-system transformations at the Unity C# wrapper boundary (`O` inertial: `y` up, gravity `-y`; `L` body: `x` forward, `y` up, `z` right).
3 **Rotations & Quaternions:** Quaternions are ordered `(w, x, y, z)` using `Boost.QVM`. `A_RL` maps `L` coordinates to `R` (`r_R = A_RL * r_L`). Euler sequences: `S123` (`Rz(psi) Ry(theta) Rx(phi)`) and `B123` (`Rx Ry Rz`).
4. **Thread Safety:** In Unity async mode, the physics loop runs on a separate thread (`start_thread()` with lock-free triple buffers for inputs/outputs). Never call Unity main-thread-only APIs (`Transform`, `GameObject`, `Debug.Log` inside tight loops) from the physics thread.
5. **Parameters (single source of truth):** every physics parameter is one leaf of `schema/parameters.yaml` (unit, default, bounds, documentation). Add or change parameters there and run `py -3 schema/tools/generate_params.py generate`: it writes the C++ structs and descriptor tables, `ModelParams.g.cs` and `ModelParamsMeta.g.cs` (into the Unity project). Never edit generated files. The parameter UI is built from the metadata table (`ModelParamsMeta`) and `NativeParameterSet`; do not duplicate UI elements or hand written parameter classes for physics parameters. Parameters that are no physics (camera, lighting, audio, ...) stay in `Helicopter_Parameter.cs`.
6. **Collision & Environments:** Skymaps and collision meshes (`collision_object.obj` for blade resets, `collision_landing_object.obj` for skid ground contact) live under `HoverHere/Assets/StreamingAssets/Skymaps/`.
7. **Helicopter Models:** Only the `Logo600SE_V3` pack (`HoverHere/Assets/StreamingAssets/Helicopters/Logo600SE_V3/`) is in the public repo due to Git size limits; the tests and tools read its parameter and mechanics files. Other local packs are optional (git-ignored) and only give warnings in the golden tests.


## C API & C# Binding Rules
- **Symbol Visibility:** Default visibility is `hidden` (`CMAKE_C_VISIBILITY_PRESET hidden`). Any new C API functions intended for `hoverhere.dll` must use the explicit export macro in `c_api/`.
- **ABI & Struct Layout:** Any changes to structs exposed across `c_api/`, `schema/`, or `bindings/csharp/` must pass the C# layout tests in CTest, and the rebuilt `hoverhere.dll` must be copied/updated in the Unity project plugins folder when syncing Unity and committed together with the change (the DLL is tracked in git, a clone has no other source for it). Change `HH_ABI_VERSION` (`sim_api.h`) and `HoverHereSim.ExpectedAbiVersion` (`HoverHereNative.cs`) together on every incompatible change.
- **Parameter sets:** `ModelParams` crosses the C API as raw bytes (`hh_params_*`, `hh_sim_set_parameters`). A schema change changes its layout; the generated C# struct carries the schema fingerprint and `HoverHereParams.EnsureCompatible()` refuses a DLL from another schema. After every schema change run the generator, rebuild, and run CTest (`csharp_layout`, `csharp_interop`, `schema_up_to_date`).
