using System.Runtime.CompilerServices;
using EnergySaverMod.Source.Core.Helper;
using EnergySaverMod.Source.Core.Mod;
using RimWorld;
using Verse;

namespace EnergySaverMod.Source.Core.Container;

/// <summary>What the player chose for one building, and what the mod remembers about it.</summary>
public class BuildingState
{
	/// <summary>"Allow Use Building".</summary>
	public bool Allowed = true;
	/// <summary>"Allow Switch Power"; null = the default for this building.</summary>
	public bool? SwitchPower;
	public OverlayHandle? ForbidOverlay;
	/// <summary>An autonomous work table had a bill at the last check.</summary>
	public bool HadBill;
	/// <summary>On standby (switched off by the mod): whether the "needs power" mark is drawn. Null = not on standby.</summary>
	public bool? ShowsNeedsPower;
}

public static class FlickableContainer
{
	// Weak and by reference, so entries die with their building. Never key by Thing: Thing.Equals compares id numbers,
	// which repeat in every save, so a loaded building would get the entry of the one from before the load.
	private static readonly ConditionalWeakTable<CompFlickable, BuildingState> states = new();

	public static BuildingState StateOf(CompFlickable flickable) => states.GetValue(flickable, _ => new BuildingState());

	public static bool GetIsAllowed(Thing thing) => GetIsAllowed(thing?.TryGetComp<CompFlickable>());

	public static bool GetIsAllowed(CompFlickable flickable) =>
		flickable == null || EnerySaverModSettings.bShouldHideForbidBuilding || StateOf(flickable).Allowed;

	/// <summary>"Allow Switch Power": by default on for buildings that do not work without power.</summary>
	public static bool GetShouldSwitchPower(Thing thing)
	{
		if (!PatchesHelper.IsManageable(thing))
		{
			return false;
		}

		return StateOf(thing.TryGetComp<CompFlickable>()).SwitchPower ?? !PatchesHelper.CanWorkWithoutPower(thing);
	}

	public static bool GetShouldSwitchPower(CompFlickable flickable) => flickable != null && GetShouldSwitchPower(flickable.parent);
}
