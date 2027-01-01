# HoverHere — Repository Instructions

## Project Overview

**HoverHere** is an open-source RC model helicopter simulator focused on high-realism flight dynamics (centered on the LOGO 600 SE V3), built with **Unity 6000.5.6f1 (URP)** and VR support (OpenXR).

## Repository Layout

- `HoverHere/` — Main Unity 6.5 project (`Assets/`, `Packages/`, `ProjectSettings/`). Main scene: `HoverHere/Assets/Scenes/Main.unity`.
- `HoverHerePhysics/` — Standalone/reference physics engine and ODE solver modules.
- `HelperFiles/` — Supporting utilities, scripts, and reference assets.
- `out/` — Build outputs (do not commit generated artifacts unless explicitly requested).

## Core Architectural Rules (CRITICAL)

1. **Right-Handed Coordinate System:** The core flight physics and ODE calculation kernel use a **right-handed** coordinate system, whereas Unity uses a **left-handed** coordinate system. Always verify coordinate-system transformations whenever bridging physics state (`HoverHerePhysics` / calculation kernel) with Unity `Transform`, `Quaternion`, or `Vector3` APIs.

2. **Thread Safety:** The physics calculation kernel (30+ coupled first-order ODEs solved via explicit Runge–Kutta for rigid body dynamics, main rotor flapping, brushless motor/shafts/blades, and FBL/gyro/governor controllers) runs on a **separate high-frequency thread**. Never call Unity main-thread-only APIs (`Transform`, `GameObject`, `Debug.Log` inside tight loops, etc.) directly from the physics thread.

3. **Auto-Generated Parameter UI:** Physics parameters are defined once in `HoverHerePhysics/schema/parameters.yaml` (generated C++ structs and C# `ModelParams`/metadata); parameters that are no physics stay in `Helicopter_Parameter.cs`. Both are persisted to `Application.persistentDataPath`. The in-game parameter menu builds automatically from these definitions—do not manually duplicate UI elements for new parameters.

4. **Collision \& Environments:** Skymaps and collision meshes (`collision\_object.obj` for blade resets, `collision\_landing\_object.obj` with AABB + dual-point skid contact detection) live under `HoverHere/Assets/StreamingAssets/Skymaps/`.

5. **Helicopter Models:** Helicopters are runtime packs (`HelperFiles/HelicopterPack/HELICOPTER\_PACK\_SPEC.md`). Only the `Logo600SE\_V3` pack (`HoverHere/Assets/StreamingAssets/Helicopters/Logo600SE\_V3/`) is in the repo due to Git size limits; other packs are git-ignored local copies or downloads. `Helicopters\_Available` in `Main.unity` stays empty, its slots are created at runtime - do not add scene helicopter models or `Resources` fallbacks.

## Formatting \& Tooling

- Respect the repository's `.clang-format` rules when editing C/C++ or formatted source files.

- When working inside the `HoverHere/` subfolder, follow the Unity 6.5 C# and MCP rules defined in `HoverHere/AGENTS.md`.
