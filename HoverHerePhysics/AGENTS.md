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
   - `HoverHerePhysics/` contains the C++20 physics engine (`hoverhere.dll`, C API in `c_api/`, C# bindings in `bindings/csharp/`).
   - `HoverHere/` still contains `Helicopter_ODE.cs` and C# simulation scripts; `hoverhere.dll` is currently integrated alongside/into the C# codebase rather than fully replacing all C# physics files yet.
   - Before modifying flight physics, check how `Helicopter_ODE.cs` and the `hoverhere.dll` bindings interact so neither side gets out of sync, and do not delete `Helicopter_ODE.cs` unless explicitly instructed.
2. **Right-Handed Coordinate System:** The core flight physics and ODE calculation kernel use a **right-handed** coordinate system, whereas Unity uses a **left-handed** coordinate system. Always verify coordinate-system transformations at the Unity C# wrapper boundary (`O` inertial: `y` up, gravity `-y`; `L` body: `x` forward, `y` up, `z` right).
3 **Rotations & Quaternions:** Quaternions are ordered `(w, x, y, z)` using `Boost.QVM`. `A_RL` maps `L` coordinates to `R` (`r_R = A_RL * r_L`). Euler sequences: `S123` (`Rz(psi) Ry(theta) Rx(phi)`) and `B123` (`Rx Ry Rz`).
4. **Thread Safety:** In Unity async mode, the physics loop runs on a separate thread (`start_thread()` with lock-free triple buffers for inputs/outputs). Never call Unity main-thread-only APIs (`Transform`, `GameObject`, `Debug.Log` inside tight loops) from the physics thread.
5. **Auto-Generated Parameter UI:** Simulation and helicopter parameters are stored in a unified parameter structure and persisted to `Application.persistentDataPath`. The in-game parameter menu builds automatically from this structure—do not manually duplicate UI elements for new parameters.
6. **Collision & Environments:** Skymaps and collision meshes (`collision_object.obj` for blade resets, `collision_landing_object.obj` for skid ground contact) live under `HoverHere/Assets/StreamingAssets/Skymaps/`.
7. **Helicopter Models:** Only the `Logo600SE_V3` model is included in the public repo due to Git size limits. Do not break scene references when `Helicopters_Available` contains only `Logo600SE_V3`.


## C API & C# Binding Rules
- **Symbol Visibility:** Default visibility is `hidden` (`CMAKE_C_VISIBILITY_PRESET hidden`). Any new C API functions intended for `hoverhere.dll` must use the explicit export macro in `c_api/`.
- **ABI & Struct Layout:** Any changes to structs exposed across `c_api/`, `schema/`, or `bindings/csharp/` must pass the C# layout tests in CTest, and the rebuilt `hoverhere.dll` must be copied/updated in the Unity project plugins folder when syncing Unity.
