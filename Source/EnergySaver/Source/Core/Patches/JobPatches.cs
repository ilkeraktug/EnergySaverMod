using EnergySaverMod.Source.Core.Container;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverMod.Source.Core.Patches;

[HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
public static class Pawn_JobTracker_StartJob_Patches
{
	public static void Postfix(Pawn_JobTracker __instance)
	{
		if (FacilityHelper.BenchOf(__instance?.curJob) is not Building building || !building.Spawned)
		{
			return;
		}

		FacilityHelper.Refresh(building);

		if (building is Building_ResearchBench)
		{
			FacilityHelper.RefreshResearchFacilities(building.Map);
		}
	}
}
