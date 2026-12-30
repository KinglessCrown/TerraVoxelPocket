using System;
using System.Reflection;
using log4net;
using Terraria.ModLoader;

namespace TerraVoxelPocket.Common.Systems;

internal static class TerraVoxelBridge
{
	private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
	private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	public static bool Available { get; private set; }
	public static Mod TerraVoxelMod { get; private set; }
	public static Assembly Code { get; private set; }

	// Rendering types & members
	public static Type VoxelRendererType { get; private set; }
	public static FieldInfo VoxelRendererBlockSampler { get; private set; }
	public static MethodInfo VoxelRendererDrawScene { get; private set; }
	public static MethodInfo VoxelRendererDrawBehind { get; private set; }
	public static MethodInfo VoxelRendererUploadMeshes { get; private set; }

	public static Type ObjectCardBatchType { get; private set; }
	public static MethodInfo ObjectCardBatchSend { get; private set; }
	public static FieldInfo OcbDevice { get; private set; }
	public static FieldInfo OcbBuffer { get; private set; }
	public static FieldInfo OcbVertices { get; private set; }
	public static FieldInfo OcbGlow0 { get; private set; }
	public static FieldInfo OcbGlow1 { get; private set; }
	public static FieldInfo OcbQuads { get; private set; }
	public static FieldInfo OcbGlowQuads { get; private set; }
	public static FieldInfo OcbSent { get; private set; }

	public static Type SpriteGuardType { get; private set; }
	public static FieldInfo SpriteGuardOn { get; private set; }
	public static FieldInfo SpriteGuardBooks { get; private set; }
	public static FieldInfo SpriteGuardBuffers { get; private set; }
	public static Type RingBookType { get; private set; }

	public static Type SceneShadersType { get; private set; }
	public static FieldInfo SceneShadersBroken { get; private set; }
	public static FieldInfo SceneShadersLevel { get; private set; }
	public static PropertyInfo SceneShadersThrowing { get; private set; }

	public static Type OutlineType { get; private set; }
	public static FieldInfo OutlineOn { get; private set; }
	public static FieldInfo OutlineShown { get; private set; }

	public static Type HeatPassType { get; private set; }
	public static MethodInfo HeatPassDraw { get; private set; }

	public static Type SceneResolutionType { get; private set; }
	public static MethodInfo SceneResolutionScaled { get; private set; }

	public static Type AdaptiveViewType { get; private set; }
	public static MethodInfo AdaptiveViewUpdate { get; private set; }
	public static FieldInfo AdaptiveViewLimit { get; private set; }
	public static FieldInfo AdaptiveViewTarget { get; private set; }
	public static FieldInfo AdaptiveViewFrames { get; private set; }
	public static FieldInfo AdaptiveViewSlow { get; private set; }
	public static FieldInfo AdaptiveViewFast { get; private set; }
	public static FieldInfo AdaptiveViewSeconds { get; private set; }
	public static PropertyInfo AdaptiveViewRadius { get; private set; }

	public static Type BlockSwayUpdateType { get; private set; }
	public static MethodInfo BlockSwayBefore3 { get; private set; }

	public static Type EdgeRendererType { get; private set; }
	public static FieldInfo EdgeRendererWanted { get; private set; }
	public static MethodInfo EdgeRendererFollow { get; private set; }

	public static Type UnevenEdgesType { get; private set; }
	public static FieldInfo UnevenEdgesOn { get; private set; }

	// World & Core types
	public static Type VoxelWorldType { get; private set; }
	public static FieldInfo VoxelWorldMaxJobs { get; private set; }
	public static MethodInfo VoxelWorldSetViewRadius { get; private set; }

	public static Type MenuBackgroundType { get; private set; }
	public static MethodInfo MenuBackgroundShow { get; private set; }
	public static MethodInfo MenuBackgroundLetGo { get; private set; }

	public static Type VoxelConfigType { get; private set; }

	public static bool Initialize(ILog log)
	{
		Clear();

		if (!ModLoader.TryGetMod("TerraVoxel", out Mod mod) || mod?.Code == null)
		{
			log.Info("TerraVoxel is not enabled; TerraVoxelPocket patches are idle.");
			return false;
		}

		TerraVoxelMod = mod;
		Code = mod.Code;
		Available = true;

		VoxelRendererType = Code.GetType("TerraVoxel.Rendering.VoxelRenderer");
		VoxelRendererBlockSampler = VoxelRendererType?.GetField("BlockSampler", AnyStatic);
		VoxelRendererDrawScene = VoxelRendererType?.GetMethod("DrawScene", AnyInstance);
		VoxelRendererDrawBehind = VoxelRendererType?.GetMethod("DrawBehind", AnyInstance);
		VoxelRendererUploadMeshes = VoxelRendererType?.GetMethod("UploadMeshes", AnyInstance);

		ObjectCardBatchType = Code.GetType("TerraVoxel.Rendering.ObjectCardBatch");
		ObjectCardBatchSend = ObjectCardBatchType?.GetMethod("Send", AnyInstance);
		OcbDevice = ObjectCardBatchType?.GetField("_device", AnyInstance);
		OcbBuffer = ObjectCardBatchType?.GetField("_buffer", AnyInstance);
		OcbVertices = ObjectCardBatchType?.GetField("_vertices", AnyInstance);
		OcbGlow0 = ObjectCardBatchType?.GetField("_glow0", AnyInstance);
		OcbGlow1 = ObjectCardBatchType?.GetField("_glow1", AnyInstance);
		OcbQuads = ObjectCardBatchType?.GetField("_quads", AnyInstance);
		OcbGlowQuads = ObjectCardBatchType?.GetField("_glowQuads", AnyInstance);
		OcbSent = ObjectCardBatchType?.GetField("_sent", AnyInstance);

		SpriteGuardType = Code.GetType("TerraVoxel.Rendering.SpriteGuard");
		SpriteGuardOn = SpriteGuardType?.GetField("On", AnyStatic);
		SpriteGuardBooks = SpriteGuardType?.GetField("_books", AnyStatic);
		SpriteGuardBuffers = SpriteGuardType?.GetField("_buffers", AnyStatic);
		RingBookType = Code.GetType("TerraVoxel.Rendering.RingBook");

		SceneShadersType = Code.GetType("TerraVoxel.Rendering.SceneShaders");
		SceneShadersBroken = SceneShadersType?.GetField("s_broken", AnyStatic);
		SceneShadersLevel = SceneShadersType?.GetField("Level", AnyStatic);
		SceneShadersThrowing = SceneShadersType?.GetProperty("Throwing", AnyStatic);

		OutlineType = Code.GetType("TerraVoxel.Rendering.Outline");
		OutlineOn = OutlineType?.GetField("On", AnyStatic);
		OutlineShown = OutlineType?.GetField("Shown", AnyStatic);

		HeatPassType = Code.GetType("TerraVoxel.Rendering.HeatPass");
		HeatPassDraw = HeatPassType?.GetMethod("Draw", AnyInstance);

		SceneResolutionType = Code.GetType("TerraVoxel.Rendering.SceneResolution");
		SceneResolutionScaled = SceneResolutionType?.GetMethod("Scaled", AnyStatic);

		AdaptiveViewType = Code.GetType("TerraVoxel.Rendering.AdaptiveView");
		AdaptiveViewUpdate = AdaptiveViewType?.GetMethod("Update", AnyInstance);
		AdaptiveViewLimit = AdaptiveViewType?.GetField("_limit", AnyInstance);
		AdaptiveViewTarget = AdaptiveViewType?.GetField("_target", AnyInstance);
		AdaptiveViewFrames = AdaptiveViewType?.GetField("_frames", AnyInstance);
		AdaptiveViewSlow = AdaptiveViewType?.GetField("_slow", AnyInstance);
		AdaptiveViewFast = AdaptiveViewType?.GetField("_fast", AnyInstance);
		AdaptiveViewSeconds = AdaptiveViewType?.GetField("_seconds", AnyInstance);
		AdaptiveViewRadius = AdaptiveViewType?.GetProperty("Radius", AnyInstance);

		BlockSwayUpdateType = Code.GetType("TerraVoxel.Rendering.BlockSwayUpdate");
		if (BlockSwayUpdateType != null)
		{
			foreach (MethodInfo method in BlockSwayUpdateType.GetMethods(AnyStatic))
			{
				if (method.Name == "Before" && method.GetParameters().Length == 3)
				{
					BlockSwayBefore3 = method;
					break;
				}
			}
		}

		EdgeRendererType = Code.GetType("TerraVoxel.Rendering.EdgeRenderer");
		EdgeRendererWanted = EdgeRendererType?.GetField("Wanted", AnyStatic);
		EdgeRendererFollow = EdgeRendererType?.GetMethod("Follow", AnyInstance);

		UnevenEdgesType = Code.GetType("TerraVoxel.World.UnevenEdges");
		UnevenEdgesOn = UnevenEdgesType?.GetField("On", AnyStatic);

		VoxelWorldType = Code.GetType("TerraVoxel.World.VoxelWorld");
		VoxelWorldMaxJobs = VoxelWorldType?.GetField("_maxJobs", AnyInstance);
		VoxelWorldSetViewRadius = VoxelWorldType?.GetMethod("SetViewRadius", AnyInstance);

		MenuBackgroundType = Code.GetType("TerraVoxel.Core.MenuBackground");
		MenuBackgroundShow = MenuBackgroundType?.GetMethod("Show", AnyStatic);
		MenuBackgroundLetGo = MenuBackgroundType?.GetMethod("LetGo", AnyStatic);

		VoxelConfigType = Code.GetType("TerraVoxel.Core.VoxelConfig");

		log.Info($"TerraVoxelPocket attached to TerraVoxel v{mod.Version}.");
		return true;
	}

	public static object GetTerraVoxelConfigInstance()
	{
		if (VoxelConfigType == null)
		{
			return null;
		}

		MethodInfo getInstance = typeof(ModContent)
			.GetMethod(nameof(ModContent.GetInstance), BindingFlags.Static | BindingFlags.Public)?
			.MakeGenericMethod(VoxelConfigType);

		return getInstance?.Invoke(null, null);
	}

	public static void Clear()
	{
		Available = false;
		TerraVoxelMod = null;
		Code = null;
		VoxelRendererType = null;
		VoxelRendererBlockSampler = null;
		VoxelRendererDrawScene = null;
		VoxelRendererDrawBehind = null;
		VoxelRendererUploadMeshes = null;
		ObjectCardBatchType = null;
		ObjectCardBatchSend = null;
		OcbDevice = null;
		OcbBuffer = null;
		OcbVertices = null;
		OcbGlow0 = null;
		OcbGlow1 = null;
		OcbQuads = null;
		OcbGlowQuads = null;
		OcbSent = null;
		SpriteGuardType = null;
		SpriteGuardOn = null;
		SpriteGuardBooks = null;
		SpriteGuardBuffers = null;
		RingBookType = null;
		SceneShadersType = null;
		SceneShadersBroken = null;
		SceneShadersLevel = null;
		SceneShadersThrowing = null;
		OutlineType = null;
		OutlineOn = null;
		OutlineShown = null;
		HeatPassType = null;
		HeatPassDraw = null;
		SceneResolutionType = null;
		SceneResolutionScaled = null;
		AdaptiveViewType = null;
		AdaptiveViewUpdate = null;
		AdaptiveViewLimit = null;
		AdaptiveViewTarget = null;
		AdaptiveViewFrames = null;
		AdaptiveViewSlow = null;
		AdaptiveViewFast = null;
		AdaptiveViewSeconds = null;
		AdaptiveViewRadius = null;
		BlockSwayUpdateType = null;
		BlockSwayBefore3 = null;
		EdgeRendererType = null;
		EdgeRendererWanted = null;
		EdgeRendererFollow = null;
		UnevenEdgesType = null;
		UnevenEdgesOn = null;
		VoxelWorldType = null;
		VoxelWorldMaxJobs = null;
		VoxelWorldSetViewRadius = null;
		MenuBackgroundType = null;
		MenuBackgroundShow = null;
		MenuBackgroundLetGo = null;
		VoxelConfigType = null;
	}
}
