using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Helper;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Patches;

/// <summary>
/// The marks on a building the mod handles: the big "forbidden" mark with "Allow Use Building" off; on standby no
/// "switched off" mark, but "needs power" when it could not get power. Everything else is the game's own.
/// </summary>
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
			if (!PatchesHelper.OnStandby(parent, flickable))
			{
				state.ShowsNeedsPower = null;
				return true;
			}

			drawer.Disable(parent, ref ___overlayPowerOff);
			bool needsPower = !PatchesHelper.CanPowerOnDemand((Building)parent);
			state.ShowsNeedsPower = needsPower;
			if (!needsPower)
			{
				drawer.Disable(parent, ref ___overlayNeedsPower);
			}
			else if (___overlayNeedsPower == null)
			{
				___overlayNeedsPower = drawer.Enable(parent, OverlayTypes.NeedsPower);
			}

			return false;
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
