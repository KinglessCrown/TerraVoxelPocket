using log4net;
using Terraria;
using Terraria.ModLoader;

namespace TerraVoxelPocket.Common.Systems;

public sealed class PatchOrchestrator : ModSystem
{
	private static ILog _log;
	private static bool _installed;

	public override void PostSetupContent()
	{
		if (Main.dedServ)
		{
			return;
		}

		_log = Mod.Logger;
		if (!TerraVoxelBridge.Initialize(_log))
		{
			return;
		}

		OpenGLPatches.Install(_log);
		MobilePerfPatches.Install(_log);
		_installed = true;

		_log.Info("TerraVoxelPocket: All OpenGL compatibility and mobile optimization patches active.");
	}

	public static void RefreshRuntimeState()
	{
		if (!_installed || _log == null || !TerraVoxelBridge.Available)
		{
			return;
		}

		OpenGLPatches.ApplyRuntimeToggles(_log);
		MobilePerfPatches.ApplyRuntimeToggles(_log);
	}

	public override void Unload()
	{
		_installed = false;
		OpenGLPatches.Unload();
		MobilePerfPatches.Unload();
		TerraVoxelBridge.Clear();
		_log = null;
	}
}
