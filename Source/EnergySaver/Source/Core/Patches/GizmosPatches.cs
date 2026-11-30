using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Helper;
using EnergySaverMod.Source.Core.Mod;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace EnergySaverMod.Source.Core.Patches;

[HarmonyPatch(typeof(CompFlickable), nameof(CompFlickable.CompGetGizmosExtra))]
public static class CompFlickable_CompGetGizmosExtra_Patches
{
	private static readonly MethodInfo updateOverlays = AccessTools.Method(typeof(CompPowerTrader), "UpdateOverlays");

	public static void Postfix(ref IEnumerable<Gizmo> __result, CompFlickable __instance)
	{
		if (PatchesHelper.IsManageable(__instance.parent) && __instance.parent.Faction == Faction.OfPlayer)
		{
			__result = WithModButtons(__result, __instance);
		}
	}

	private static IEnumerable<Gizmo> WithModButtons(IEnumerable<Gizmo> gizmos, CompFlickable flickable)
	{
		Building building = (Building)flickable.parent;

		// The game's own power button is only redundant while the mod is switching the building.
		bool hideVanilla = EnerySaverModSettings.bShouldHideTogglePower && FlickableContainer.GetShouldSwitchPower(building);
		string vanillaDesc = ((CompProperties_Flickable)flickable.props).commandDescKey.Translate().ToString();

		foreach (Gizmo gizmo in gizmos)
		{
			if (hideVanilla && gizmo is Command command && command.defaultDesc == vanillaDesc)
			{
				continue;
			}

			yield return gizmo;
		}

		bool switching = FlickableContainer.GetShouldSwitchPower(building);
		yield return new Command_Toggle
		{
			hotKey = KeyBindingDefOf.Misc4,
			icon = switching ? TextureContainer.SwitchTexGreen : TextureContainer.SwitchTexRed,
			defaultLabel = "shouldSwitchPowerLabel".Translate(),
			defaultDesc = "shouldSwitchPowerDesc".Translate(),
			isActive = () => FlickableContainer.GetShouldSwitchPower(building),
			toggleAction = () => ToggleSwitchPower(building, flickable),
		};

		if (!EnerySaverModSettings.bShouldHideForbidBuilding)
		{
			yield return new Command_Toggle
			{
				hotKey = KeyBindingDefOf.Command_ItemForbid,
				icon = TexCommand.ForbidOff,
				defaultLabel = "allowUseBuildingUsageLabel".Translate(),
				defaultDesc = "allowUseBuildingUsageDesc".Translate(),
				isActive = () => FlickableContainer.GetIsAllowed(flickable),
				toggleAction = () => ToggleAllowed(building, flickable),
			};
		}
	}

	private static void ToggleSwitchPower(Building building, CompFlickable flickable)
	{
		FlickableContainer.StateOf(flickable).SwitchPower = !FlickableContainer.GetShouldSwitchPower(building);

		if (FlickableContainer.GetShouldSwitchPower(building))
		{
			FacilityHelper.Refresh(building);
		}
		else if (FlickableContainer.GetIsAllowed(flickable))
		{
			// handing the building back to the player: never leave it switched off
			PatchesHelper.SetSwitch(flickable, true);
		}
	}

	private static void ToggleAllowed(Building building, CompFlickable flickable)
	{
		BuildingState state = FlickableContainer.StateOf(flickable);
		state.Allowed = !state.Allowed;

		if (!state.Allowed)
		{
			PatchesHelper.SetSwitch(flickable, false);
			StopUsers(building);
		}
		else if (FlickableContainer.GetShouldSwitchPower(building))
		{
			FacilityHelper.Refresh(building);
		}
		else
		{
			PatchesHelper.SetSwitch(flickable, true);
		}

		CompPowerTrader trader = building.GetComp<CompPowerTrader>();
		if (trader != null)
		{
			updateOverlays.Invoke(trader, null);
		}
	}

	private static void StopUsers(Building building)
	{
		if (!building.Spawned)
		{
			return;
		}

		foreach (Pawn pawn in building.Map.mapPawns.AllPawnsSpawned.ToList())
		{
			if (FacilityHelper.BenchOf(pawn.CurJob) == building)
			{
				pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
			}
		}
	}
}
