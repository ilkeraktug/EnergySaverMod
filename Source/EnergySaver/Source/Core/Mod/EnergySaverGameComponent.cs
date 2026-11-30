using System.Linq;
using EnergySaverMod.Source.Core.Container;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Mod;

public class EnergySaverGameComponent : GameComponent
{
	/// <summary>The mod has already been part of this game.</summary>
	private bool initialized;

	public EnergySaverGameComponent(Game game)
	{
	}

	public override void StartedNewGame() => initialized = true;

	public override void LoadedGame()
	{
		if (initialized)
		{
			return;
		}

		initialized = true;

		// first load of a save made without the mod: switch off what nobody is using
		if (EnerySaverModSettings.bShouldLoadPowerStateAfterLoad)
		{
			foreach (Map map in Find.Maps)
			{
				foreach (Building building in map.listerBuildings.allBuildingsColonist.ToList())
				{
					FacilityHelper.Refresh(building);
				}
			}
		}
	}

	public override void ExposeData() => Scribe_Values.Look(ref initialized, "energySaverInitialized", false);

	/// <summary>Mech gestators start and stop forming without any job starting or ending.</summary>
	public override void GameComponentTick()
	{
		if (Find.TickManager.TicksGame % 60 != 0)
		{
			return;
		}

		foreach (Map map in Find.Maps)
		{
			foreach (Building_WorkTableAutonomous table in map.listerBuildings.AllBuildingsColonistOfClass<Building_WorkTableAutonomous>().ToList())
			{
				CompFlickable flickable = table.GetComp<CompFlickable>();
				if (flickable == null)
				{
					continue;
				}

				BuildingState state = FlickableContainer.StateOf(flickable);
				bool hasBill = table.ActiveBill != null;
				if (hasBill || state.HadBill)
				{
					FacilityHelper.Refresh(table);
				}

				state.HadBill = hasBill;
			}
		}
	}
}
