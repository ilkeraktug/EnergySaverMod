using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Helper;
using EnergySaverMod.Source.Core.Mod;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Patches;

[HarmonyPatch(typeof(Building), nameof(Building.SpawnSetup))]
public static class Building_SpawnSetup_Patches
{
	public static void Postfix(Building __instance, bool respawningAfterLoad)
	{
		// a loaded game keeps the switch states the game itself saved
		if (respawningAfterLoad)
		{
			return;
		}

		CompFlickable flickable = __instance.GetComp<CompFlickable>();
		if (!FlickableContainer.GetIsAllowed(flickable))
		{
			// moved while "Allow Use Building" is off: the game switches a moved building on again
			PatchesHelper.SetSwitch(flickable, false);
		}
		else if (EnerySaverModSettings.bShouldSpawnUnpowered)
		{
			FacilityHelper.Refresh(__instance);
		}
	}
}

[HarmonyPatch(typeof(ResearchProjectDef), nameof(ResearchProjectDef.CanBeResearchedAt))]
public static class ResearchProjectDef_CanBeResearchedAt_Patches
{
	public static void Postfix(ref bool __result, ResearchProjectDef __instance, Building_ResearchBench bench, bool ignoreResearchBenchPowerStatus)
	{
		if (ignoreResearchBenchPowerStatus || bench == null)
		{
			return;
		}

		if (!FlickableContainer.GetIsAllowed(bench))
		{
			__result = false;
		}
		else if (!__result && PatchesHelper.CanPowerOnDemand(bench))
		{
			// everything but the bench's own power still has to be right
			__result = __instance.CanBeResearchedAt(bench, true);
		}
	}
}

/// <summary>A switched-off multi-analyzer that will be switched on when needed counts as active.</summary>
[HarmonyPatch(typeof(CompFacility), nameof(CompFacility.CanBeActive), MethodType.Getter)]
public static class CompFacility_CanBeActive_Patches
{
	public static void Postfix(ref bool __result, CompFacility __instance)
	{
		if (!__result && __instance.parent is Building building && PatchesHelper.CanPowerOnDemand(building))
		{
			__result = true;
		}
	}
}

[HarmonyPatch(typeof(Building_WorkTable), nameof(Building_WorkTable.UsableForBillsAfterFueling))]
public static class Building_WorkTable_UsableForBillsAfterFueling_Patches
{
	public static void Postfix(ref bool __result, Building_WorkTable __instance)
	{
		if (!FlickableContainer.GetIsAllowed(__instance))
		{
			__result = false;
		}
		else if (!__result && PatchesHelper.CanPowerOnDemand(__instance))
		{
			__result = true;
		}
	}
}

[HarmonyPatch(typeof(Building_WorkTable), nameof(Building_WorkTable.CurrentlyUsableForBills))]
public static class Building_WorkTable_CurrentlyUsableForBills_Patches
{
	public static void Postfix(ref bool __result, Building_WorkTable __instance)
	{
		if (!FlickableContainer.GetIsAllowed(__instance))
		{
			__result = false;
		}
		else if (!__result && __instance.UsableForBillsAfterFueling() && PatchesHelper.CanPowerOnDemand(__instance)
		         && (__instance.GetComp<CompRefuelable>()?.HasFuel ?? true))
		{
			__result = true;
		}
	}
}
