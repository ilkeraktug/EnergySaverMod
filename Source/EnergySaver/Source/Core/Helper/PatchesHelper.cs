using System.Collections.Generic;
using System.Linq;
using EnergySaverMod.Source.Core.Container;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Helper;

/// <summary>Which buildings the mod handles, and how it reads and sets their power.</summary>
public static class PatchesHelper
{
	private static HashSet<ThingDef> researchFacilities;

	/// <summary>Facilities with a power switch that research benches link to (in the base game: the multi-analyzer).</summary>
	public static HashSet<ThingDef> ResearchFacilityDefs => researchFacilities ??= new HashSet<ThingDef>(
		DefDatabase<ThingDef>.AllDefsListForReading
			.Where(d => d.thingClass != null && typeof(Building_ResearchBench).IsAssignableFrom(d.thingClass))
			.SelectMany(d => d.GetCompProperties<CompProperties_AffectedByFacilities>()?.linkableFacilities ?? Enumerable.Empty<ThingDef>())
			.Where(d => d.GetCompProperties<CompProperties_Flickable>() != null));

	/// <summary>Work tables, research benches and research facilities that have a power switch.</summary>
	public static bool IsManageable(Thing thing)
	{
		if (thing is not (Building_WorkTable or Building_ResearchBench) && (thing is not Building || !ResearchFacilityDefs.Contains(thing.def)))
		{
			return false;
		}

		return thing.TryGetComp<CompFlickable>() != null;
	}

	public static bool CanWorkWithoutPower(Thing thing) =>
		thing.TryGetComp<CompPowerTrader>() == null || thing.def.building.unpoweredWorkTableWorkSpeedFactor > 0f;

	/// <summary>The mod switches this building: "Allow Switch Power" is on and it is the player's.</summary>
	public static bool Controls(Thing thing) => FlickableContainer.GetShouldSwitchPower(thing) && thing.Faction == Faction.OfPlayer;

	/// <summary>
	/// Has no power now, but would get it once the mod switches it on. Everything else that stops a building
	/// (breakdown, solar flare, empty grid, "Allow Use Building") still does.
	/// </summary>
	public static bool CanPowerOnDemand(Building building)
	{
		if (building == null || !building.Spawned || !Controls(building) || !FlickableContainer.GetIsAllowed(building))
		{
			return false;
		}

		CompPowerTrader trader = building.GetComp<CompPowerTrader>();
		if (trader == null || trader.PowerOn || trader.PowerNet == null)
		{
			return false;
		}

		if (building.GetComp<CompBreakdownable>()?.BrokenDown == true || building.Map.gameConditionManager.ElectricityDisabled(building.Map))
		{
			return false;
		}

		float need = trader.Props.PowerConsumption * CompPower.WattsToWattDaysPerTick;
		return trader.PowerNet.CurrentStoredEnergy() > need || trader.PowerNet.CurrentEnergyGainRate() > need;
	}

	private static readonly System.Action<CompPowerTrader> updateOverlays =
		AccessTools.MethodDelegate<System.Action<CompPowerTrader>>(AccessTools.Method(typeof(CompPowerTrader), "UpdateOverlays"));

	/// <summary>Redraws the power marks (switched off, needs power, forbidden) of a building.</summary>
	public static void UpdateOverlays(CompPowerTrader trader)
	{
		if (trader?.parent.Spawned == true)
		{
			updateOverlays(trader);
		}
	}

	/// <summary>
	/// Switched off by the mod because nobody needs it. Such a building is ready, not off: it gets no "switched off"
	/// mark, only "needs power" when it could not get power once someone wants it.
	/// </summary>
	public static bool OnStandby(Thing thing, CompFlickable flickable) =>
		!flickable.SwitchIsOn && thing is Building && Controls(thing) && FlickableContainer.GetIsAllowed(flickable);

	private static readonly AccessTools.FieldRef<CompFlickable, bool> wantSwitchOn =
		AccessTools.FieldRefAccess<CompFlickable, bool>("wantSwitchOn");

	public static void SetSwitch(CompFlickable flickable, bool value)
	{
		if (flickable == null)
		{
			return;
		}

		wantSwitchOn(flickable) = value;
		flickable.SwitchIsOn = value;

		// a flick the player had ordered is moot now
		flickable.parent.Map?.designationManager.TryRemoveDesignationOn(flickable.parent, DesignationDefOf.Flick);
	}
}
