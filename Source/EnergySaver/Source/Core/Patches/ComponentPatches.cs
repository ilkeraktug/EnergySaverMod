using EnergySaverMod.Source.Core.Container;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Patches;

/// <summary>The big "forbidden" mark on a building with "Allow Use Building" off.</summary>
[HarmonyPatch(typeof(CompPowerTrader), "UpdateOverlays")]
public static class CompPowerTrader_UpdateOverlays_Patches
{
	public static bool Prefix(CompPowerTrader __instance, ref OverlayHandle? ___overlayPowerOff, ref OverlayHandle? ___overlayNeedsPower)
	{
		ThingWithComps parent = __instance.parent;
		CompFlickable flickable = parent?.GetComp<CompFlickable>();
		if (flickable == null || !parent.Spawned)
		{
			return true;
		}

		BuildingState state = FlickableContainer.StateOf(flickable);
		OverlayDrawer drawer = parent.Map.overlayDrawer;
		drawer.Disable(parent, ref state.ForbidOverlay);

		if (FlickableContainer.GetIsAllowed(flickable))
		{
			return true;
		}

		drawer.Disable(parent, ref ___overlayPowerOff);
		drawer.Disable(parent, ref ___overlayNeedsPower);
		state.ForbidOverlay = drawer.Enable(parent, OverlayTypes.ForbiddenBig);
		return false;
	}
}

[HarmonyPatch(typeof(Building), nameof(Building.DeSpawn))]
public static class Building_DeSpawn_Patches
{
	public static void Prefix(Building __instance)
	{
		CompFlickable flickable = __instance.GetComp<CompFlickable>();
		if (flickable != null && __instance.Spawned)
		{
			__instance.Map.overlayDrawer.Disable(__instance, ref FlickableContainer.StateOf(flickable).ForbidOverlay);
		}
	}
}
