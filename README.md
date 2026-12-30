# TerraVoxel Pocket Optimizer (`TerraVoxelPocket`)

**Created by The Kindest (Discord: `@qeul`)**

An OpenGL / OpenGL ES compatibility and mobile performance companion mod for **3D Terraria (`TerraVoxel`)**, built specifically for **TML-Pocket Launcher** and OpenGL players.

> This mod does **not** redistribute or modify any `TerraVoxel` source code or assets. It loads cleanly after `TerraVoxel` (`weakReferences = TerraVoxel`, `sortAfter = TerraVoxel`, `side = Client`) and applies safe runtime patches via `MonoModHooks` and reflection.

---

## Features

### OpenGL / TML-Pocket Compatibility
- **Block Sampler LOD Bias Fix:** Replaces `VoxelRenderer.BlockSampler` loads in `DrawScene` with an OpenGL ES-safe `SamplerState` (`MipMapLevelOfDetailBias = 0f`), avoiding `GL_INVALID_ENUM` errors on GL4ES / Android OpenGL ES drivers.
- **Single-`Discard` `ObjectCardBatch` Upload:** Combines main and glow card quads into a single contiguous `SetData(..., SetDataOptions.Discard)` upload, eliminating `SetDataOptions.NoOverwrite` calls that stall or corrupt on OpenGL ES.
- **Configurable `SpriteGuard` Mode:** Choose between **Disable** (recommended for TML-Pocket), **Compact Pool** (shrinks TerraVoxel's OpenGL `SpriteBatch` VBO pool from `656` down to `72` buffers), or **TerraVoxel Default**.
- **Safe DX9 Shader Block:** Prevents `Scene.fxc` (`ps_3_0` `tex2Dgrad` + `SurfaceFormat.Single` `R32F` shadow maps) from crashing OpenGL ES drivers.
- **Skips Fragile / Extra Passes:** Disables 2-stream `SkinnedEffect` creature outlines, desert/hell `HeatPass` full-screen distortion RTs, and the `RearCamera` double-render pass.

### Mobile Performance & Memory
- **25%–100% Resolution Scale:** Unlocks `SceneResolution.Scaled` below TerraVoxel's built-in `50%` minimum.
- **2-Chunk Minimum Render Distance:** Allows `AdaptiveView` and `VoxelWorld` to scale down to `2–3` chunks on low-end mobile GPUs instead of clamping at `4`.
- **No Foliage Sway VBO Stalls:** Skips per-frame `VertexBuffer.SetData` calls on static chunk VBOs (`BlockSwayUpdate.Before`).
- **Chunk Upload & Worker Throttling:** Caps per-frame chunk vertex uploads (default `60,000` vs `300,000`) and background worker threads (`VoxelWorld._maxJobs`, default `2` vs up to `6`) to reduce stutter and thermal throttling.
- **VRAM Savings:** Disables the ~26+ MB chipped block edges atlas (`EdgeRenderer` / `UnevenEdges`), disables the 3D title menu background, and applies mobile-friendly defaults to TerraVoxel's `VoxelConfig`.

---

## Installation (TML-Pocket Launcher / PC tModLoader)

1. Download **`TerraVoxelPocket.tmod`** from the [Releases](https://github.com/KinglessCrown/TerraVoxelPocket/releases) page.
2. Copy `TerraVoxelPocket.tmod` into your tModLoader `Mods/` folder.
3. Enable both **3D Terraria (`TerraVoxel`)** and **TerraVoxel Pocket Optimizer (`TerraVoxelPocket`)**.
4. Adjust any toggle live in **Settings → Mod Configuration → TerraVoxel Pocket Optimizer**.

---

## Building from Source

1. Clone this repository into your tModLoader `ModSources/TerraVoxelPocket/` directory (next to `tModLoader.targets`).
2. Build via **Workshop → Develop Mods → Build** in tModLoader (or `dotnet tModLoader.dll -build ModSources/TerraVoxelPocket`).

---

## Credits
- **Created by:** The Kindest (Discord: `@qeul`) / @KinglessCrown
- **Original 3D Terraria Mod (`TerraVoxel`):** ambatuzeus / TerraVoxel team
