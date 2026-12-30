**Created by The Kindest (Discord: `@qeul`)**

OpenGL / OpenGL ES compatibility and mobile performance companion mod for **3D Terraria (`TerraVoxel`)**, built for **TML-Pocket Launcher** and OpenGL players. Built against tModLoader `v2026.10.3.1` (`weakReferences = TerraVoxel`, `sortAfter = TerraVoxel`, `side = Client`).

### OpenGL / TML-Pocket Fixes
- Removes unsupported `MipMapLevelOfDetailBias` (`-0.5`) from `VoxelRenderer.BlockSampler` (fixes `GL_INVALID_ENUM` on OpenGL ES / GL4ES).
- Replaces `SetDataOptions.NoOverwrite` uploads in `ObjectCardBatch.Send` with a single contiguous `SetDataOptions.Discard` upload.
- Adds configurable `SpriteGuard` mode (`Disable`, `CompactPool` shrinking 656 VBOs down to 72, or `TerraVoxelDefault`).
- Blocks unsafe DX9 `ps_3_0` / `R32F` shadow-map shaders (`SceneShaders`) on OpenGL ES.
- Disables fragile 2-stream `SkinnedEffect` entity outlines, `HeatPass` screen distortion RT, and `RearCamera` double-render pass.

### Mobile Performance & Memory
- Unlocks Resolution Scale down to **25%** (TerraVoxel normally stops at 50%).
- Unlocks Render Distance and Dynamic Render Distance down to **2 chunks** (normally stops at 4).
- Disables per-frame static `VertexBuffer.SetData` foliage sway stalls (`BlockSwayUpdate`).
- Caps per-frame chunk vertex upload budget (`60,000` default vs `300,000`) and background worker jobs (`2` default vs up to `6`).
- Disables the ~26+ MB chipped block edges atlas (`EdgeRenderer` / `UnevenEdges`) and 3D title menu background.

### Installation
1. Download **`TerraVoxelPocket.tmod`** below.
2. Place it into your tModLoader / TML-Pocket `Mods/` folder.
3. Enable both **3D Terraria (`TerraVoxel`)** and **TerraVoxel Pocket Optimizer (`TerraVoxelPocket`)**.
4. Tune settings live under **Settings → Mod Configuration → TerraVoxel Pocket Optimizer**.
