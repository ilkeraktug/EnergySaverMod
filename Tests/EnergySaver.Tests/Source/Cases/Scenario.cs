using System;
using System.Collections.Generic;
using System.Linq;
using EnergySaverMod.Source.Core.Container;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Shared building blocks for the cases.</summary>
public static class Scenario
{
	public static WorkTypeDef Work(string name) => DefDatabase<WorkTypeDef>.GetNamed(name);
	public static WorkTypeDef Crafting => Work("Crafting");
	public static WorkTypeDef Smithing => Work("Smithing");
	public static WorkTypeDef Tailoring => Work("Tailoring");
	public static WorkTypeDef Cooking => Work("Cooking");
	public static WorkTypeDef Research => Work("Research");

	/// <summary>Electric work table with its usual recipe and who works it.</summary>
	public static (string table, string recipe, WorkTypeDef work) Job(string kind) => kind switch
	{
		"smelter" => ("ElectricSmelter", "ExtractMetalFromSlag", Crafting),
		"smithy" => ("ElectricSmithy", "Make_MeleeWeapon_Knife", Smithing),
		"stove" => ("ElectricStove", "CookMealSimple", Cooking),
		"tailoring" => ("ElectricTailoringBench", "Make_Apparel_TribalA", Tailoring),
		_ => throw new ArgumentException(kind),
	};

	/// <summary>The cell (relative) tables are built on: close enough to the power row to connect.</summary>
	public static IntVec3 TableCell => C(10, PowerRow + 4);

	public static Building BuildTable(string kind) => Build(Job(kind).table, TableCell);

	public static Wait WaitWorking(Pawn p, Thing building) =>
		Wait.Until(() => WorkingAt(p, building), $"{p.LabelShort} to start working at the {building.def.defName}", 2500);

	/// <summary>Working and standing at the bench (past the ingredient-hauling part of the job).</summary>
	public static Wait WaitAtBench(Pawn p, Thing building, int timeout = 5000) =>
		Wait.Until(() => WorkingAt(p, building) && p.Position == building.InteractionCell && !p.pather.Moving,
			$"{p.LabelShort} to stand working at the {building.def.defName}", timeout);

	/// <summary>Watches for <paramref name="ticks"/> ticks whether the worker ever starts working at the building.</summary>
	public static IEnumerable<object> Watch(Pawn p, Thing building, Action sawWork, int ticks = 600)
	{
		for (int i = 0; i < ticks / 5; i++)
		{
			yield return Wait.Ticks(5);
			if (WorkingAt(p, building)) { sawWork(); yield break; }
		}
	}

	/// <summary>Stops a colonist the way a player does: draft.</summary>
	public static void Draft(Pawn p) => p.drafter.Drafted = true;

	/// <summary>A building's buttons, read with it selected (some, like hydroponics' plant picker, need that).</summary>
	public static List<Command> Commands(Thing thing)
	{
		Find.Selector.ClearSelection();
		Find.Selector.Select(thing, false, false);
		List<Command> commands = thing.GetGizmos().OfType<Command>().ToList();
		Find.Selector.ClearSelection();
		return commands;
	}

	public static Command FindGizmo(Thing thing, string labelKey) =>
		Commands(thing).FirstOrDefault(c => c.defaultLabel == labelKey.Translate().ToString());

	/// <summary>The game's own "Toggle power" button.</summary>
	public static bool HasVanillaPowerButton(Thing thing) =>
		Commands(thing).Any(c => c.defaultDesc == ((CompProperties_Flickable)thing.TryGetComp<CompFlickable>().props).commandDescKey.Translate().ToString());

	public static bool HasSwitchButton(Thing thing) => FindGizmo(thing, "shouldSwitchPowerLabel") != null;
	public static bool HasForbidButton(Thing thing) => FindGizmo(thing, "allowUseBuildingUsageLabel") != null;

	/// <summary>Clicks the mod's "Allow Use Building" toggle.</summary>
	public static void ClickForbid(TestContext t, Thing thing)
	{
		var button = FindGizmo(thing, "allowUseBuildingUsageLabel") as Command_Toggle;
		t.Require(button != null, $"no 'Allow Use Building' button on {thing.def.defName}");
		button.toggleAction();
	}

	/// <summary>Clicks the mod's "Allow Switch Power" toggle.</summary>
	public static void ClickSwitchPower(TestContext t, Thing thing)
	{
		var button = FindGizmo(thing, "shouldSwitchPowerLabel") as Command_Toggle;
		t.Require(button != null, $"no 'Allow Switch Power' button on {thing.def.defName}");
		button.toggleAction();
	}

	public static bool Managed(Thing thing) => FlickableContainer.GetShouldSwitchPower(thing);

	/// <summary>Wait until a switched-on building actually gets power (the net turns traders on with a delay).</summary>
	public static Wait WaitPowered(Building b) => Wait.Until(() => Powered(b), $"the {b.def.defName} to get power", 3000);

	public static string PowerState(Building b)
	{
		CompPowerTrader trader = b.GetComp<CompPowerTrader>();
		return $"switchOn={Flick(b)?.SwitchIsOn} powerOn={trader?.PowerOn} net={(trader?.PowerNet == null ? "none" : $"stored={trader.PowerNet.CurrentStoredEnergy():F1}")} " +
		       $"flare={b.Map.gameConditionManager.ElectricityDisabled(b.Map)} allowed={EnergySaverMod.Source.Core.Container.FlickableContainer.GetIsAllowed(b)} managed={Managed(b)} broken={b.GetComp<CompBreakdownable>()?.BrokenDown}";
	}

	static readonly System.Reflection.FieldInfo overlayPowerOff = HarmonyLib.AccessTools.Field(typeof(CompPowerTrader), "overlayPowerOff");
	static readonly System.Reflection.FieldInfo overlayNeedsPower = HarmonyLib.AccessTools.Field(typeof(CompPowerTrader), "overlayNeedsPower");

	/// <summary>The power marks the game draws on the building: "switched off" (PowerOff) and "needs power" (NeedsPower). Empty = none.</summary>
	public static string PowerIcons(Thing thing)
	{
		CompPowerTrader trader = thing.TryGetComp<CompPowerTrader>();
		if (trader == null) return "";
		var icons = new List<string>();
		if (overlayPowerOff.GetValue(trader) != null) icons.Add("switched-off");
		if (overlayNeedsPower.GetValue(trader) != null) icons.Add("needs-power");
		return string.Join("+", icons);
	}

	/// <summary>Steam report: "always the energy missing logo, even when in use". In use = no power mark at all.</summary>
	public static void ExpectNoPowerIcon(TestContext t, Thing thing, string when) =>
		t.Expect(PowerIcons(thing) == "", $"{thing.def.defName} shows the {PowerIcons(thing)} icon {when}");

	public static bool Usable(Building table) => ((Building_WorkTable)table).CurrentlyUsableForBills();

	/// <summary>A research project with no facility requirement that this bench can work on.</summary>
	public static ResearchProjectDef PlainProject(Building bench) =>
		DefDatabase<ResearchProjectDef>.AllDefsListForReading
			.Where(p => !p.IsFinished && p.requiredResearchFacilities.NullOrEmpty() && p.techprintCount == 0
			            && p.CanBeResearchedAt((Building_ResearchBench)bench, true))
			.OrderByDescending(p => p.baseCost).ThenBy(p => p.defName, StringComparer.Ordinal).FirstOrDefault()
		?? throw new SkipException("no researchable project left");

	public static void StartProject(ResearchProjectDef project) => Find.ResearchManager.SetCurrentProject(project);

	/// <summary>A hi-tech bench at relative (x, PowerRow+4) with an active research project.</summary>
	public static Building ResearchBench(int x = 10)
	{
		Building bench = Build("HiTechResearchBench", C(x, PowerRow + 4));
		if (Find.ResearchManager.GetProject() == null) StartProject(PlainProject(bench));
		return bench;
	}

	public static Building MultiAnalyzer(int x = 16) => Build("MultiAnalyzer", C(x, PowerRow + 4));

	public static void RequireLinked(TestContext t, Building bench, Building analyzer) =>
		t.Require(bench.TryGetComp<CompAffectedByFacilities>().LinkedFacilitiesListForReading.Contains(analyzer),
			"multi-analyzer did not link to the research bench");
}
