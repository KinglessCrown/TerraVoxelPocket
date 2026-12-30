using System;
using System.Reflection;
using log4net;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using TerraVoxelPocket.Common.Config;

namespace TerraVoxelPocket.Common.Systems;

internal static class MobilePerfPatches
{
	private delegate int OrigAdaptiveUpdate(object self, int limit, bool enabled, bool cap30, double elapsed, bool playing);
	private delegate int HookAdaptiveUpdate(OrigAdaptiveUpdate orig, object self, int limit, bool enabled, bool cap30, double elapsed, bool playing);

	private static bool _appliedMobileDefaults;

	public static void Install(ILog log)
	{
		InstallResolutionScalePatch(log);
		InstallAdaptiveViewPatch(log);
		InstallVoxelWorldPatch(log);
		InstallBlockSwayPatch(log);
		InstallUploadBudgetPatch(log);
		InstallEdgeRendererPatch(log);
		InstallMenuBackgroundPatch(log);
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

		if (cfg.DisableChippedBlockEdges && TerraVoxelBridge.EdgeRendererWanted != null)
		{
			try
			{
				TerraVoxelBridge.EdgeRendererWanted.SetValue(null, false);
			}
			catch (Exception ex)
			{
				log.Warn($"MobilePerfPatches: Could not disable EdgeRenderer.Wanted: {ex.Message}");
			}
		}

		if (cfg.ApplyMobileDefaultsToTerraVoxel && !_appliedMobileDefaults)
		{
			ApplyMobileDefaultsToTerraVoxelConfig(cfg, log);
			_appliedMobileDefaults = true;
		}
		else if (!cfg.ApplyMobileDefaultsToTerraVoxel)
		{
			_appliedMobileDefaults = false;
		}
	}

	public static void Unload()
	{
		_appliedMobileDefaults = false;
	}

	private static void InstallResolutionScalePatch(ILog log)
	{
		if (TerraVoxelBridge.SceneResolutionScaled == null)
		{
			log.Warn("MobilePerfPatches: SceneResolution.Scaled not found; skipping resolution scale unlock.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.SceneResolutionScaled, (Func<Func<int, int, int>, int, int, int>)OnSceneResolutionScaled);
		log.Info("MobilePerfPatches: Installed SceneResolution.Scaled (25%-100% range) hook.");
	}

	private static int OnSceneResolutionScaled(Func<int, int, int> orig, int size, int percent)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg == null || cfg.ResolutionScaleOverride <= 0)
		{
			return orig(size, percent);
		}

		int scale = Math.Clamp(cfg.ResolutionScaleOverride, 25, 100);
		return Math.Max(1, (int)(((long)size * scale + 50L) / 100L));
	}

	private static void InstallAdaptiveViewPatch(ILog log)
	{
		if (TerraVoxelBridge.AdaptiveViewUpdate == null ||
			TerraVoxelBridge.AdaptiveViewLimit == null ||
			TerraVoxelBridge.AdaptiveViewTarget == null ||
			TerraVoxelBridge.AdaptiveViewFrames == null ||
			TerraVoxelBridge.AdaptiveViewSlow == null ||
			TerraVoxelBridge.AdaptiveViewFast == null ||
			TerraVoxelBridge.AdaptiveViewSeconds == null ||
			TerraVoxelBridge.AdaptiveViewRadius == null)
		{
			log.Warn("MobilePerfPatches: AdaptiveView members not found; skipping extended low render distance hook.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.AdaptiveViewUpdate, new HookAdaptiveUpdate(OnAdaptiveViewUpdate));
		log.Info("MobilePerfPatches: Installed AdaptiveView.Update (2-chunk minimum + max cap) hook.");
	}

	private static int OnAdaptiveViewUpdate(OrigAdaptiveUpdate orig, object self, int limit, bool enabled, bool cap30, double elapsed, bool playing)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg == null)
		{
			return orig(self, limit, enabled, cap30, elapsed, playing);
		}

		int maxDist = Math.Clamp(cfg.MaxRenderDistance, 2, 32);
		int minDist = Math.Clamp(cfg.MinDynamicRenderDistance, 2, maxDist);
		int cappedLimit = Math.Clamp(Math.Min(limit, maxDist), minDist, 32);

		int target = cap30 ? 30 : 60;
		int prevLimit = (int)TerraVoxelBridge.AdaptiveViewLimit.GetValue(self);
		int prevTarget = (int)TerraVoxelBridge.AdaptiveViewTarget.GetValue(self);
		int radius = (int)TerraVoxelBridge.AdaptiveViewRadius.GetValue(self);

		if (!enabled || cappedLimit != prevLimit || target != prevTarget)
		{
			TerraVoxelBridge.AdaptiveViewLimit.SetValue(self, cappedLimit);
			TerraVoxelBridge.AdaptiveViewTarget.SetValue(self, target);
			TerraVoxelBridge.AdaptiveViewRadius.SetValue(self, cappedLimit);
			ResetAdaptiveSample(self);
			return cappedLimit;
		}

		if (radius < minDist || radius > cappedLimit)
		{
			radius = Math.Clamp(radius, minDist, cappedLimit);
			TerraVoxelBridge.AdaptiveViewRadius.SetValue(self, radius);
		}

		if (!playing || elapsed <= 0.0 || elapsed > 0.25)
		{
			ResetAdaptiveSample(self);
			return radius;
		}

		double seconds = (double)TerraVoxelBridge.AdaptiveViewSeconds.GetValue(self) + elapsed;
		int frames = (int)TerraVoxelBridge.AdaptiveViewFrames.GetValue(self) + 1;
		if (seconds < 1.0)
		{
			TerraVoxelBridge.AdaptiveViewSeconds.SetValue(self, seconds);
			TerraVoxelBridge.AdaptiveViewFrames.SetValue(self, frames);
			return radius;
		}

		double fps = frames / seconds;
		TerraVoxelBridge.AdaptiveViewFrames.SetValue(self, 0);
		TerraVoxelBridge.AdaptiveViewSeconds.SetValue(self, 0.0);

		int slow = (int)TerraVoxelBridge.AdaptiveViewSlow.GetValue(self);
		int fast = (int)TerraVoxelBridge.AdaptiveViewFast.GetValue(self);

		slow = (fps < target * 0.85 && radius > minDist) ? (slow + 1) : 0;
		fast = (fps >= target * 0.96 && radius < cappedLimit) ? (fast + 1) : 0;

		if (slow >= 2)
		{
			radius = Math.Max(minDist, radius - 1);
			TerraVoxelBridge.AdaptiveViewRadius.SetValue(self, radius);
			ResetAdaptiveSample(self);
		}
		else if (fast >= 6)
		{
			radius = Math.Min(cappedLimit, radius + 1);
			TerraVoxelBridge.AdaptiveViewRadius.SetValue(self, radius);
			ResetAdaptiveSample(self);
		}
		else
		{
			TerraVoxelBridge.AdaptiveViewSlow.SetValue(self, slow);
			TerraVoxelBridge.AdaptiveViewFast.SetValue(self, fast);
		}

		return radius;
	}

	private static void ResetAdaptiveSample(object self)
	{
		TerraVoxelBridge.AdaptiveViewSeconds.SetValue(self, 0.0);
		TerraVoxelBridge.AdaptiveViewFrames.SetValue(self, 0);
		TerraVoxelBridge.AdaptiveViewSlow.SetValue(self, 0);
		TerraVoxelBridge.AdaptiveViewFast.SetValue(self, 0);
	}

	private static void InstallVoxelWorldPatch(ILog log)
	{
		if (TerraVoxelBridge.VoxelWorldSetViewRadius == null)
		{
			log.Warn("MobilePerfPatches: VoxelWorld.SetViewRadius not found; skipping view radius & worker cap hook.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.VoxelWorldSetViewRadius, (Action<Action<object, int>, object, int>)OnSetViewRadius);
		log.Info("MobilePerfPatches: Installed VoxelWorld.SetViewRadius + worker job cap hook.");
	}

	private static void OnSetViewRadius(Action<object, int> orig, object self, int radius)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg != null)
		{
			int maxRadius = Math.Clamp(cfg.MaxRenderDistance, 2, 32);
			if (radius > maxRadius)
			{
				radius = maxRadius;
			}

			if (TerraVoxelBridge.VoxelWorldMaxJobs != null)
			{
				try
				{
					int wantedJobs = Math.Clamp(cfg.MaxWorldWorkerJobs, 1, 6);
					int currentJobs = (int)TerraVoxelBridge.VoxelWorldMaxJobs.GetValue(self);
					if (currentJobs != wantedJobs)
					{
						TerraVoxelBridge.VoxelWorldMaxJobs.SetValue(self, wantedJobs);
					}
				}
				catch
				{
					// Ignore if runtime prohibits mutating readonly instance field
				}
			}
		}

		orig(self, radius);
	}

	private static void InstallBlockSwayPatch(ILog log)
	{
		if (TerraVoxelBridge.BlockSwayBefore3 == null)
		{
			log.Warn("MobilePerfPatches: BlockSwayUpdate.Before(3) not found; skipping sway upload guard.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.BlockSwayBefore3, (Action<Action<object, object, Vector3>, object, object, Vector3>)OnBlockSwayBefore);
		log.Info("MobilePerfPatches: Installed BlockSwayUpdate.Before static-VBO upload guard.");
	}

	private static void OnBlockSwayBefore(Action<object, object, Vector3> orig, object mesh, object sway, Vector3 offset)
	{
		if (PocketOptConfig.Instance?.DisableBlockSwayUploads == true)
		{
			return;
		}

		orig(mesh, sway, offset);
	}

	private static void InstallUploadBudgetPatch(ILog log)
	{
		if (TerraVoxelBridge.VoxelRendererUploadMeshes == null)
		{
			log.Warn("MobilePerfPatches: VoxelRenderer.UploadMeshes not found; skipping upload budget throttle.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.VoxelRendererUploadMeshes, (Action<Action<object, object, int>, object, object, int>)OnUploadMeshes);
		log.Info("MobilePerfPatches: Installed VoxelRenderer.UploadMeshes budget throttle.");
	}

	private static void OnUploadMeshes(Action<object, object, int> orig, object self, object world, int vertexBudget)
	{
		PocketOptConfig cfg = PocketOptConfig.Instance;
		if (cfg != null)
		{
			int cap = Math.Clamp(cfg.ChunkUploadVertexBudget, 20000, 300000);
			if (vertexBudget > cap)
			{
				vertexBudget = cap;
			}
		}

		orig(self, world, vertexBudget);
	}

	private static void InstallEdgeRendererPatch(ILog log)
	{
		if (TerraVoxelBridge.EdgeRendererFollow == null)
		{
			log.Warn("MobilePerfPatches: EdgeRenderer.Follow not found; skipping chipped edge atlas guard.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.EdgeRendererFollow, (Action<Action<object, object>, object, object>)OnEdgeRendererFollow);
		log.Info("MobilePerfPatches: Installed EdgeRenderer.Follow chipped-edge VRAM guard.");
	}

	private static void OnEdgeRendererFollow(Action<object, object> orig, object self, object world)
	{
		if (PocketOptConfig.Instance?.DisableChippedBlockEdges == true && TerraVoxelBridge.EdgeRendererWanted != null)
		{
			TerraVoxelBridge.EdgeRendererWanted.SetValue(null, false);
		}

		orig(self, world);
	}

	private static void InstallMenuBackgroundPatch(ILog log)
	{
		if (TerraVoxelBridge.MenuBackgroundShow == null)
		{
			log.Warn("MobilePerfPatches: MenuBackground.Show not found; skipping 3D menu background guard.");
			return;
		}

		MonoModHooks.Add(TerraVoxelBridge.MenuBackgroundShow, (Action<Action>)OnMenuBackgroundShow);
		log.Info("MobilePerfPatches: Installed MenuBackground.Show guard.");
	}

	private static void OnMenuBackgroundShow(Action orig)
	{
		if (PocketOptConfig.Instance?.Disable3DMenuBackground == true)
		{
			TerraVoxelBridge.MenuBackgroundLetGo?.Invoke(null, null);
			return;
		}

		orig();
	}

	private static void ApplyMobileDefaultsToTerraVoxelConfig(PocketOptConfig cfg, ILog log)
	{
		try
		{
			object tvConfig = TerraVoxelBridge.GetTerraVoxelConfigInstance();
			if (tvConfig == null)
			{
				return;
			}

			Type t = tvConfig.GetType();
			SetBoolMember(t, tvConfig, "Culling", true);
			SetBoolMember(t, tvConfig, "ChippedBlockEdges", !cfg.DisableChippedBlockEdges);
			SetBoolMember(t, tvConfig, "ThreeDClouds", false);
			SetBoolMember(t, tvConfig, "MenuBackground3D", !cfg.Disable3DMenuBackground);
			SetBoolMember(t, tvConfig, "ContactShadows", false);
			SetBoolMember(t, tvConfig, "LighterCombat", true);
			SetBoolMember(t, tvConfig, "DynamicRenderDistance", true);
			SetBoolMember(t, tvConfig, "RainParticles", false);
			SetBoolMember(t, tvConfig, "MovingLights", false);
			SetBoolMember(t, tvConfig, "RearCamera", false);

			FieldInfo shadersField = t.GetField("Shaders", BindingFlags.Instance | BindingFlags.Public);
			if (shadersField != null && cfg.DisableUnsafeDX9Shaders)
			{
				shadersField.SetValue(tvConfig, Enum.ToObject(shadersField.FieldType, 0));
			}

			log.Info("MobilePerfPatches: Applied mobile-friendly defaults to TerraVoxel's VoxelConfig.");
		}
		catch (Exception ex)
		{
			log.Warn($"MobilePerfPatches: Could not apply defaults to TerraVoxel VoxelConfig: {ex.Message}");
		}
	}

	private static void SetBoolMember(Type type, object instance, string name, bool value)
	{
		PropertyInfo prop = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
		if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
		{
			prop.SetValue(instance, value);
			return;
		}

		FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public);
		if (field != null && field.FieldType == typeof(bool))
		{
			field.SetValue(instance, value);
		}
	}
}
