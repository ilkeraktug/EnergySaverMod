using System.Linq;
using EnergySaverMod.Source.Core.Helper;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverMod.Source.Core.Container;

/// <summary>Who needs a building right now, and switching it to match.</summary>
public static class FacilityHelper
{
	/// <summary>The building a job uses (bill, research, item analysis), or null.</summary>
	public static Thing BenchOf(Job job)
	{
		if (job == null)
		{
			return null;
		}

		if (job.def == JobDefOf.DoBill || job.def == JobDefOf.Research)
		{
			return job.targetA.Thing;
		}

		return job.def == JobDefOf.AnalyzeItem ? job.targetB.Thing : null;
	}

	private static bool UsedByPawn(Thing building, Job ending)
	{
		if (!building.Spawned)
		{
			return false;
		}

		foreach (Pawn pawn in building.Map.mapPawns.AllPawnsSpawned)
		{
			Job job = pawn.CurJob;
			if (job != null && job != ending && BenchOf(job) == building)
			{
				return true;
			}
		}

		return false;
	}

	/// <param name="ending">A job that is just ending and so does not count any more.</param>
	public static bool InUse(Building building, Job ending = null)
	{
		// a mech gestator works on its own once a colonist has loaded it
		if (building is Building_WorkTableAutonomous autonomous && autonomous.ActiveBill != null && autonomous.ActiveBill.State != FormingState.Gathering)
		{
			return true;
		}

		if (PatchesHelper.ResearchFacilityDefs.Contains(building.def))
		{
			CompFacility facility = building.GetComp<CompFacility>();
			if (facility != null)
			{
				foreach (Thing linked in facility.LinkedBuildings)
				{
					if (linked is Building_ResearchBench && UsedByPawn(linked, ending))
					{
						return true;
					}
				}
			}
		}

		return UsedByPawn(building, ending);
	}

	/// <summary>Switches a building the mod controls on if something needs it, off if not.</summary>
	public static void Refresh(Building building, Job ending = null)
	{
		if (building == null || !building.Spawned || !PatchesHelper.Controls(building))
		{
			return;
		}

		PatchesHelper.SetSwitch(building.GetComp<CompFlickable>(), FlickableContainer.GetIsAllowed(building) && InUse(building, ending));
	}

	/// <summary>All of them, not just the linked ones: a bench destroyed mid-research is not linked any more.</summary>
	public static void RefreshResearchFacilities(Map map, Job ending = null)
	{
		if (map == null)
		{
			return;
		}

		foreach (ThingDef def in PatchesHelper.ResearchFacilityDefs)
		{
			foreach (Thing thing in map.listerThings.ThingsOfDef(def).ToList())
			{
				Refresh(thing as Building, ending);
			}
		}
	}
}
