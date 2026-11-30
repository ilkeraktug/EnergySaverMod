using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Helper;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Patches.ExposeData;

/// <summary>
/// Saves the two toggles. The switch itself is saved by the game.
/// Key names are those of earlier versions of the mod.
/// </summary>
[HarmonyPatch(typeof(CompFlickable), nameof(CompFlickable.PostExposeData))]
public static class CompFlickable_ExposeData_Patcher
{
	public static void Postfix(CompFlickable __instance)
	{
		if (!PatchesHelper.IsManageable(__instance.parent))
		{
			return;
		}

		BuildingState state = FlickableContainer.StateOf(__instance);
		bool byDefault = !PatchesHelper.CanWorkWithoutPower(__instance.parent);
		bool switchPower = state.SwitchPower ?? byDefault;

		Scribe_Values.Look(ref state.Allowed, "flickableContainer", true);
		Scribe_Values.Look(ref switchPower, "switchPowerContainer", byDefault);

		if (Scribe.mode == LoadSaveMode.LoadingVars)
		{
			state.SwitchPower = switchPower == byDefault ? null : switchPower;
		}
	}
}
