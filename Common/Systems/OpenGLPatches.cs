using System;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;
using TerraVoxelPocket.Common.Config;

namespace TerraVoxelPocket.Common.Systems;

internal static class OpenGLPatches
{
	private delegate bool OrigHeatDraw(
		object self,
		GraphicsDevice device,
		SpriteBatch batch,
		ref RenderTarget2D scene,
		float strength,
		Vector2 at,
		float fieldOfView,
		int screenWidth,
		int screenHeight);

	private static readonly int[] CompactSpriteGuardCounts = { 48, 16, 8 };

	private static SamplerState _safePointSampler;
	private static SamplerState _safeMipSampler;
	private static VertexPositionColorTexture[] _ocbStaging = Array.Empty<VertexPositionColorTexture>();
	private static bool _spriteGuardShrunk;

	public static void Install(ILog log)
	{
		InstallSamplerLodPatch(log);
		InstallObjectCardBatchPatch(log);
		InstallHeatPassPatch(log);
		InstallRearCameraPatch(log);
		ApplyRuntimeToggles(log);
	}

	public static void ApplyRuntimeToggles(ILog log)
	{
		if (!TerraVoxelBridge.Available)
		{
			return;
		}

		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg == null)
		{
			return;
		}

		ApplySpriteGuardMode(cfg.SpriteGuardBehavior, log);
		ApplyShaderGuard(cfg.DisableUnsafeDX9Shaders, log);
		ApplyOutlineGuard(cfg.DisableEntityOutlines, log);
	}

	public static void Unload()
	{
		try
		{
			if (TerraVoxelBridge.Available)
			{
				TerraVoxelBridge.SpriteGuardOn?.SetValue(null, true);
				TerraVoxelBridge.OutlineOn?.SetValue(null, true);
				TerraVoxelBridge.OutlineShown?.SetValue(null, true);
			}
		}
		catch
		{
			// Ignore cleanup failures during mod unload
		}

		SamplerState point = _safePointSampler;
		SamplerState mip = _safeMipSampler;
		_safePointSampler = null;
		_safeMipSampler = null;
		_ocbStaging = Array.Empty<VertexPositionColorTexture>();
		_spriteGuardShrunk = false;

		if (point != null || mip != null)
		{
			Main.QueueMainThreadAction(() =>
			{
				point?.Dispose();
				mip?.Dispose();
			});
		}
	}

	private static void InstallSamplerLodPatch(ILog log)
	{
		if (TerraVoxelBridge.VoxelRendererDrawScene == null || TerraVoxelBridge.VoxelRendererBlockSampler == null)
		{
			log.Warn("OpenGLPatches: VoxelRenderer.DrawScene or BlockSampler not found; skipping LOD bias fix.");
			return;
		}

		MonoModHooks.Modify(TerraVoxelBridge.VoxelRendererDrawScene, il =>
		{
			ILCursor c = new ILCursor(il);
			int replaced = 0;
			while (c.TryGotoNext(MoveType.After, i => i.MatchLdsfld(TerraVoxelBridge.VoxelRendererBlockSampler)))
			{
				c.EmitDelegate<Func<SamplerState, SamplerState>>(SelectBlockSampler);
				replaced++;
			}

			if (replaced == 0)
			{
				log.Warn("OpenGLPatches: Found 0 BlockSampler loads in VoxelRenderer.DrawScene.");
			}
			else
			{
				log.Info($"OpenGLPatches: Guarded {replaced} BlockSampler uses against GL_TEXTURE_LOD_BIAS.");
			}
		});
	}

	private static SamplerState SelectBlockSampler(SamplerState original)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg == null || !cfg.FixSamplerLodBias)
		{
			return original;
		}

		if (cfg.UseMipmapsOnOpenGL)
		{
			return _safeMipSampler ??= new SamplerState
			{
				Filter = TextureFilter.PointMipLinear,
				AddressU = TextureAddressMode.Clamp,
				AddressV = TextureAddressMode.Clamp,
				MipMapLevelOfDetailBias = 0f
			};
		}

		return _safePointSampler ??= new SamplerState
		{
			Filter = TextureFilter.Point,
			AddressU = TextureAddressMode.Clamp,
			AddressV = TextureAddressMode.Clamp,
			MipMapLevelOfDetailBias = 0f
		};
	}

	private static void InstallObjectCardBatchPatch(ILog log)
	{
		if (TerraVoxelBridge.ObjectCardBatchSend == null ||
			TerraVoxelBridge.OcbDevice == null ||
			TerraVoxelBridge.OcbBuffer == null ||
			TerraVoxelBridge.OcbVertices == null ||
			TerraVoxelBridge.OcbGlow0 == null ||
			TerraVoxelBridge.OcbGlow1 == null ||
			TerraVoxelBridge.OcbQuads == null ||
			TerraVoxelBridge.OcbGlowQuads == null ||
			TerraVoxelBridge.OcbSent == null)
		{
			log.Warn("OpenGLPatches: ObjectCardBatch members not found; skipping NoOverwrite fix.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.ObjectCardBatchSend, (Action<Action<object>, object>)HookObjectCardBatchSend);
		log.Info("OpenGLPatches: Installed single-Discard ObjectCardBatch.Send hook.");
	}

	private static void HookObjectCardBatchSend(Action<object> orig, object self)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg == null || !cfg.FixObjectCardBatchNoOverwrite)
		{
			orig(self);
			return;
		}

		if ((bool)TerraVoxelBridge.OcbSent.GetValue(self))
		{
			return;
		}

		TerraVoxelBridge.OcbSent.SetValue(self, true);

		int quads = (int)TerraVoxelBridge.OcbQuads.GetValue(self);
		int glowQuads = (int)TerraVoxelBridge.OcbGlowQuads.GetValue(self);
		int total = (quads + glowQuads * 2) * 4;
		if (total <= 0)
		{
			return;
		}

		GraphicsDevice device = (GraphicsDevice)TerraVoxelBridge.OcbDevice.GetValue(self);
		DynamicVertexBuffer buffer = (DynamicVertexBuffer)TerraVoxelBridge.OcbBuffer.GetValue(self);
		if (buffer == null || buffer.IsDisposed || buffer.VertexCount < total)
		{
			buffer?.Dispose();
			buffer = new DynamicVertexBuffer(
				device,
				VertexPositionColorTexture.VertexDeclaration,
				Math.Max(total, 4096) * 2,
				BufferUsage.WriteOnly);
			TerraVoxelBridge.OcbBuffer.SetValue(self, buffer);
		}

		int stride = VertexPositionColorTexture.VertexDeclaration.VertexStride;
		VertexPositionColorTexture[] vertices = (VertexPositionColorTexture[])TerraVoxelBridge.OcbVertices.GetValue(self);

		if (glowQuads <= 0)
		{
			buffer.SetData(0, vertices, 0, quads * 4, stride, SetDataOptions.Discard);
			return;
		}

		VertexPositionColorTexture[] glow0 = (VertexPositionColorTexture[])TerraVoxelBridge.OcbGlow0.GetValue(self);
		VertexPositionColorTexture[] glow1 = (VertexPositionColorTexture[])TerraVoxelBridge.OcbGlow1.GetValue(self);

		if (_ocbStaging.Length < total)
		{
			int nextSize = Math.Max(total, Math.Max(4096, _ocbStaging.Length * 2));
			_ocbStaging = new VertexPositionColorTexture[nextSize];
		}

		int mainVerts = quads * 4;
		int glowVerts = glowQuads * 4;

		if (mainVerts > 0)
		{
			Array.Copy(vertices, 0, _ocbStaging, 0, mainVerts);
		}

		Array.Copy(glow0, 0, _ocbStaging, mainVerts, glowVerts);
		Array.Copy(glow1, 0, _ocbStaging, mainVerts + glowVerts, glowVerts);

		// Single Discard upload eliminates SetDataOptions.NoOverwrite calls that stall or fail on OpenGL ES.
		buffer.SetData(0, _ocbStaging, 0, total, stride, SetDataOptions.Discard);
	}

	private static void ApplySpriteGuardMode(SpriteGuardMode mode, ILog log)
	{
		if (TerraVoxelBridge.SpriteGuardOn == null)
		{
			return;
		}

		try
		{
			if (mode == SpriteGuardMode.Disable)
			{
				TerraVoxelBridge.SpriteGuardOn.SetValue(null, false);
				return;
			}

			TerraVoxelBridge.SpriteGuardOn.SetValue(null, true);

			if (mode == SpriteGuardMode.CompactPool && !_spriteGuardShrunk)
			{
				ShrinkSpriteGuardPools(log);
			}
		}
		catch (Exception ex)
		{
			log.Warn($"OpenGLPatches: Could not update SpriteGuard mode: {ex.Message}");
		}
	}

	private static void ShrinkSpriteGuardPools(ILog log)
	{
		if (TerraVoxelBridge.SpriteGuardBooks == null ||
			TerraVoxelBridge.SpriteGuardBuffers == null ||
			TerraVoxelBridge.RingBookType == null)
		{
			return;
		}

		Array existingBooks = TerraVoxelBridge.SpriteGuardBooks.GetValue(null) as Array;
		DynamicVertexBuffer[][] existingBuffers = TerraVoxelBridge.SpriteGuardBuffers.GetValue(null) as DynamicVertexBuffer[][];
		if (existingBooks == null || existingBuffers == null || existingBooks.Length != CompactSpriteGuardCounts.Length)
		{
			return;
		}

		Array compactBooks = Array.CreateInstance(TerraVoxelBridge.RingBookType, CompactSpriteGuardCounts.Length);
		DynamicVertexBuffer[][] compactBuffers = new DynamicVertexBuffer[CompactSpriteGuardCounts.Length][];

		for (int i = 0; i < CompactSpriteGuardCounts.Length; i++)
		{
			int cap = CompactSpriteGuardCounts[i];
			compactBooks.SetValue(Activator.CreateInstance(TerraVoxelBridge.RingBookType, cap), i);
			compactBuffers[i] = new DynamicVertexBuffer[cap];
		}

		TerraVoxelBridge.SpriteGuardBooks.SetValue(null, compactBooks);
		TerraVoxelBridge.SpriteGuardBuffers.SetValue(null, compactBuffers);
		_spriteGuardShrunk = true;

		// Safely dispose any previously allocated pooled buffers on the main thread.
		Main.QueueMainThreadAction(() =>
		{
			foreach (DynamicVertexBuffer[] tier in existingBuffers)
			{
				if (tier == null)
				{
					continue;
				}

				foreach (DynamicVertexBuffer vb in tier)
				{
					vb?.Dispose();
				}
			}
		});

		log.Info("OpenGLPatches: Shrunk SpriteGuard VBO pool from 656 to 72 buffers.");
	}

	private static void ApplyShaderGuard(bool disable, ILog log)
	{
		if (TerraVoxelBridge.SceneShadersBroken == null)
		{
			return;
		}

		try
		{
			if (disable)
			{
				TerraVoxelBridge.SceneShadersBroken.SetValue(null, true);
				if (TerraVoxelBridge.SceneShadersLevel != null)
				{
					object offEnum = Enum.ToObject(TerraVoxelBridge.SceneShadersLevel.FieldType, 0);
					TerraVoxelBridge.SceneShadersLevel.SetValue(null, offEnum);
				}

				TerraVoxelBridge.SceneShadersThrowing?.SetValue(null, false);
			}
			else
			{
				TerraVoxelBridge.SceneShadersBroken.SetValue(null, false);
			}
		}
		catch (Exception ex)
		{
			log.Warn($"OpenGLPatches: Could not update SceneShaders guard: {ex.Message}");
		}
	}

	private static void ApplyOutlineGuard(bool disable, ILog log)
	{
		try
		{
			if (TerraVoxelBridge.OutlineOn != null)
			{
				TerraVoxelBridge.OutlineOn.SetValue(null, !disable);
			}

			if (TerraVoxelBridge.OutlineShown != null)
			{
				TerraVoxelBridge.OutlineShown.SetValue(null, !disable);
			}
		}
		catch (Exception ex)
		{
			log.Warn($"OpenGLPatches: Could not update Outline toggle: {ex.Message}");
		}
	}

	private delegate bool HookHeatDraw(
		OrigHeatDraw orig,
		object self,
		GraphicsDevice device,
		SpriteBatch batch,
		ref RenderTarget2D scene,
		float strength,
		Vector2 at,
		float fieldOfView,
		int screenWidth,
		int screenHeight);

	private static void InstallHeatPassPatch(ILog log)
	{
		if (TerraVoxelBridge.HeatPassDraw == null)
		{
			log.Warn("OpenGLPatches: HeatPass.Draw not found; skipping heat distortion guard.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.HeatPassDraw, new HookHeatDraw(OnHeatPassDraw));
		log.Info("OpenGLPatches: Installed HeatPass.Draw distortion guard.");
	}

	private static bool OnHeatPassDraw(
		OrigHeatDraw orig,
		object self,
		GraphicsDevice device,
		SpriteBatch batch,
		ref RenderTarget2D scene,
		float strength,
		Vector2 at,
		float fieldOfView,
		int screenWidth,
		int screenHeight)
	{
		if (PocketOptConfig.Instance?.DisableHeatDistortion == true)
		{
			return false;
		}

		return orig(self, device, batch, ref scene, strength, at, fieldOfView, screenWidth, screenHeight);
	}

	private static void InstallRearCameraPatch(ILog log)
	{
		if (TerraVoxelBridge.VoxelRendererDrawBehind == null)
		{
			log.Warn("OpenGLPatches: VoxelRenderer.DrawBehind not found; skipping rear camera guard.");
			return;
		}

		MonoModHooks.Modify(TerraVoxelBridge.VoxelRendererDrawBehind, il =>
		{
			ILCursor c = new ILCursor(il);
			ILLabel continueLabel = c.DefineLabel();
			c.EmitDelegate<Func<bool>>(() => PocketOptConfig.Instance?.DisableRearCameraPass == true);
			c.Emit(OpCodes.Brfalse, continueLabel);
			c.Emit(OpCodes.Ret);
			c.MarkLabel(continueLabel);
		});

		log.Info("OpenGLPatches: Installed VoxelRenderer.DrawBehind early-exit guard.");
	}
}
