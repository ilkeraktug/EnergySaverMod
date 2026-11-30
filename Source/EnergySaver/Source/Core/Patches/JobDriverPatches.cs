using EnergySaverMod.Source.Core.Container;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverMod.Source.Core.Patches;

[HarmonyPatch(typeof(JobDriver), "Cleanup")]
public static class JobDriver_Cleanup_Patches
{
	public static void Postfix(JobDriver __instance)
	{
		Job job = __instance?.job;
		if (FacilityHelper.BenchOf(job) is not Building building)
		{
			return;
		}

		// does nothing if the building is gone
		FacilityHelper.Refresh(building, job);

		if (building is Building_ResearchBench)
		{
			FacilityHelper.RefreshResearchFacilities(building.MapHeld ?? __instance.pawn?.MapHeld, job);
		}
	}
}
