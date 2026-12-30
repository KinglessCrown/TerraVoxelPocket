using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using TerraVoxelPocket.Common.Systems;

namespace TerraVoxelPocket.Common.Config;

public enum SpriteGuardMode
{
	Disable,
	CompactPool,
	TerraVoxelDefault
}

public sealed class PocketOptConfig : ModConfig
{
	public static PocketOptConfig Instance => ModContent.GetInstance<PocketOptConfig>();

	public override ConfigScope Mode => ConfigScope.ClientSide;

	[Header("OpenGLCompatibility")]
	[DefaultValue(true)]
	public bool FixSamplerLodBias { get; set; } = true;

	[DefaultValue(false)]
	public bool UseMipmapsOnOpenGL { get; set; } = false;

	[DefaultValue(true)]
	public bool FixObjectCardBatchNoOverwrite { get; set; } = true;

	[DefaultValue(SpriteGuardMode.Disable)]
	public SpriteGuardMode SpriteGuardBehavior { get; set; } = SpriteGuardMode.Disable;

	[DefaultValue(true)]
	public bool DisableUnsafeDX9Shaders { get; set; } = true;

	[DefaultValue(true)]
	public bool DisableEntityOutlines { get; set; } = true;

	[DefaultValue(true)]
	public bool DisableHeatDistortion { get; set; } = true;

	[DefaultValue(true)]
	public bool DisableRearCameraPass { get; set; } = true;

	[Header("MobilePerformance")]
	[DefaultValue(50)]
	[Range(0, 100)]
	[Increment(5)]
	[Slider]
	public int ResolutionScaleOverride { get; set; } = 50;

	[DefaultValue(4)]
	[Range(2, 16)]
	[Slider]
	public int MaxRenderDistance { get; set; } = 4;

	[DefaultValue(2)]
	[Range(2, 8)]
	[Slider]
	public int MinDynamicRenderDistance { get; set; } = 2;

	[DefaultValue(true)]
	public bool DisableBlockSwayUploads { get; set; } = true;

	[DefaultValue(60000)]
	[Range(20000, 300000)]
	[Increment(10000)]
	[Slider]
	public int ChunkUploadVertexBudget { get; set; } = 60000;

	[DefaultValue(2)]
	[Range(1, 6)]
	[Slider]
	public int MaxWorldWorkerJobs { get; set; } = 2;

	[DefaultValue(true)]
	public bool DisableChippedBlockEdges { get; set; } = true;

	[DefaultValue(true)]
	public bool Disable3DMenuBackground { get; set; } = true;

	[DefaultValue(true)]
	public bool ApplyMobileDefaultsToTerraVoxel { get; set; } = true;

	public override void OnChanged()
	{
		if (MinDynamicRenderDistance > MaxRenderDistance)
		{
			MinDynamicRenderDistance = MaxRenderDistance;
		}

		PatchOrchestrator.RefreshRuntimeState();
	}
}
