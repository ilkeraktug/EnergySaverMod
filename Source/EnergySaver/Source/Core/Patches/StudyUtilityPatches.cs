using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Helper;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverMod.Source.Core.Patches;

[HarmonyPatch(typeof(StudyUtility), "TryFindResearchBench")]
public static class StudyUtility_TryFindResearchBench_Patches
{
	public static bool Prefix(ref bool __result, Pawn pawn, out Building_ResearchBench bench)
	{
		bench = (Building_ResearchBench)GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
			ThingRequest.ForGroup(ThingRequestGroup.ResearchBench), PathEndMode.InteractionCell, TraverseParms.For(pawn, Danger.Some),
			validator: t => t is Building_ResearchBench candidate && pawn.CanReserve(candidate) && Usable(candidate));

		__result = bench != null;
		return false;
	}

	private static bool Usable(Building_ResearchBench bench)
	{
		if (!FlickableContainer.GetIsAllowed(bench))
		{
			return false;
		}

		CompPowerTrader trader = bench.GetComp<CompPowerTrader>();
		return trader == null || trader.PowerOn || PatchesHelper.CanPowerOnDemand(bench);
	}
}
