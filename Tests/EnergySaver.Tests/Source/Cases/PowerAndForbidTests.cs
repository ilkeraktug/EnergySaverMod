using System.Collections.Generic;
using System.Linq;
using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Mod;
using HarmonyLib;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>When a switched-off table may be used, and the "Allow Use Building" toggle.</summary>
public static class PowerAndForbidTests
{
	/// <summary>Smelter with a bill; after <paramref name="break_"/> nobody may work at it.</summary>
	static IEnumerable<object> NotUsed(TestContext t, string kind, System.Action<Building> break_, string why)
	{
		PowerSupply();
		Building table = BuildTable(kind);
		AddBill(table, Job(kind).recipe);
		yield return Wait.Ticks(60);
		t.Require(table.GetComp<CompPowerTrader>().PowerNet != null, "test setup: table not connected to the power net");
		break_(table);
		yield return Wait.Ticks(300); // a switched-on trader can take a while to get power
		t.Expect(!Usable(table), $"{table.def.defName} reports usable although {why}");
		Pawn worker = Worker(Job(kind).work);
		bool worked = false;
		foreach (object o in Watch(worker, table, () => worked = true)) yield return o;
		t.Expect(!worked, $"colonist works at the {table.def.defName} although {why}");
	}

	[EsTest("power.not_used_without_energy", PassesWithoutMod = true)]
	static IEnumerable<object> P1(TestContext t) => NotUsed(t, "smelter", _ =>
	{
		KeepBatteriesFull = false;
		foreach (Building b in CurMap.listerBuildings.allBuildingsColonist.ToList())
			b.GetComp<CompPowerBattery>()?.SetStoredEnergyPct(0f);
	}, "the batteries are empty");

	[EsTest("power.not_used_during_solar_flare", PassesWithoutMod = true)]
	static IEnumerable<object> P2(TestContext t) => NotUsed(t, "smelter", _ =>
		CurMap.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(DefDatabase<GameConditionDef>.GetNamed("SolarFlare"), 60000)), "there is a solar flare");

	[EsTest("power.broken_down_table_not_used", PassesWithoutMod = true, About = "The mod's 'usable' answer must not override a breakdown.")]
	static IEnumerable<object> P3(TestContext t) => NotUsed(t, "smelter", table =>
		table.GetComp<CompBreakdownable>().DoBreakdown(), "it is broken down");

	[EsTest("power.switched_off_table_with_power_is_usable")]
	static IEnumerable<object> P4(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(60);
		t.Expect(!IsOn(table), "smelter starts switched off");
		t.Require(table.GetComp<CompPowerTrader>().PowerNet != null, "test setup: table not connected to the power net");
		t.Expect(Usable(table), "switched-off smelter on a charged net is offered for bills");
	}

	// ---------- Allow Use Building ----------

	[EsTest("forbid.switching_table_not_used")]
	static IEnumerable<object> A1(TestContext t) => NotUsed(t, "smelter", table => ClickForbid(t, table), "'Allow Use Building' is off");

	[EsTest("forbid.tailoring_bench_not_used", About = "'Allow Use Building' off must work on tables the mod does not switch, too.")]
	static IEnumerable<object> A2(TestContext t) => NotUsed(t, "tailoring", table => ClickForbid(t, table), "'Allow Use Building' is off");

	[EsTest("forbid.unswitched_smelter_not_used", About = "'Allow Use Building' off must not depend on 'Allow Switch Power' being on.")]
	static IEnumerable<object> A3(TestContext t) => NotUsed(t, "smelter", table =>
	{
		ClickSwitchPower(t, table);
		SetSwitchLikePlayer(table, true);
		ClickForbid(t, table);
		SetSwitchLikePlayer(table, true);
	}, "'Allow Use Building' is off");

	[EsTest("forbid.research_bench_not_used")]
	static IEnumerable<object> A4(TestContext t)
	{
		PowerSupply();
		Building bench = ResearchBench();
		yield return Wait.Ticks(60);
		ClickForbid(t, bench);
		Pawn worker = Worker(Research);
		bool worked = false;
		foreach (object o in Watch(worker, bench, () => worked = true)) yield return o;
		t.Expect(!worked, "colonist researches at a bench with 'Allow Use Building' off");
	}

	[EsTest("forbid.stops_a_running_job")]
	static IEnumerable<object> A5(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, table);
		ClickForbid(t, table);
		yield return Wait.Ticks(30);
		t.Expect(!WorkingAt(worker, table), "colonist keeps working after 'Allow Use Building' was switched off");
		t.Expect(!IsOn(table), "forbidden smelter is switched off");
	}

	[EsTest("forbid.allow_again_restores_use")]
	static IEnumerable<object> A6(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(60);
		ClickForbid(t, table);
		t.Require(!Usable(table), "test setup: forbid had no effect");
		ClickForbid(t, table);
		yield return Wait.Ticks(10);
		Pawn worker = Worker(Crafting);
		yield return WaitWorking(worker, table);
		t.Expect(IsOn(table), "smelter switched on again after re-allowing");
	}

	[EsTest("forbid.reinstalled_building_stays_off", About = "'Allow Use Building' off goes with the building when it is moved: still forbidden and not left consuming power.")]
	static IEnumerable<object> A8(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("tailoring");
		yield return Wait.Ticks(30);
		ClickForbid(t, table);
		IntVec3 cell = table.Position;
		MinifiedThing package = table.MakeMinified();
		yield return Wait.DrawnFrames(3);
		var inner = (Building)package.InnerThing;
		package.InnerThing = null;
		var again = (Building)GenSpawn.Spawn(inner, cell, CurMap);
		yield return Wait.DrawnFrames(3);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(again), "forbidden bench switched on after reinstalling");
		t.Expect(!Usable(again), "forbidden bench usable after reinstalling");
	}

	[EsTest("forbid.unspawned_building_no_error", About =
		"Steam reports 2024-08 and 2025-07: a building with 'Allow Use Building' off that is not on a map (packed up, " +
		"carried by a launching gravship, or refuelled by a map generator before spawning) got a power signal and the " +
		"forbidden-mark code used its null map: NullReferenceException, gravship froze.")]
	static IEnumerable<object> A9(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(30);
		ClickForbid(t, table);
		t.Require(!FlickableContainer.GetIsAllowed(table), "test setup: forbid had no effect");
		var updateOverlays = AccessTools.Method(typeof(CompPowerTrader), "UpdateOverlays");

		// packed up: off the map, still forbidden
		MinifiedThing package = table.MakeMinified();
		yield return Wait.DrawnFrames(3);
		var inner = (ThingWithComps)package.InnerThing;
		t.Require(!inner.Spawned && inner.Map == null, "test setup: packed smelter is still on the map");
		t.Require(!FlickableContainer.GetIsAllowed(inner), "test setup: packing cleared 'Allow Use Building'");
		inner.BroadcastCompSignal("Refueled"); // what CompRefuelable.Refuel sends; CompPowerTrader redraws its marks
		updateOverlays.Invoke(inner.GetComp<CompPowerTrader>(), null);

		// never spawned, like a map generator's building (no buttons off the map, so set the choice directly)
		ThingDef def = Def(Job("smelter").table);
		var fresh = (ThingWithComps)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
		fresh.SetFaction(Faction.OfPlayer);
		FlickableContainer.StateOf(fresh.GetComp<CompFlickable>()).Allowed = false;
		fresh.BroadcastCompSignal("Refueled");
		updateOverlays.Invoke(fresh.GetComp<CompPowerTrader>(), null);

		// and back on the map it is still forbidden, with no game errors on the way
		package.InnerThing = null;
		var again = (Building)GenSpawn.Spawn(inner, table.Position, CurMap);
		yield return Wait.DrawnFrames(3);
		yield return Wait.Ticks(30);
		t.Expect(!FlickableContainer.GetIsAllowed(again), "'Allow Use Building' lost while off the map");
	}

	[EsTest("forbid.hidden_by_setting", PassesWithoutMod = true)]
	static IEnumerable<object> A7(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(60);
		EnerySaverModSettings.bShouldHideForbidBuilding = true;
		t.Expect(!HasForbidButton(table), "'Allow Use Building' button shown although hidden in the settings");
	}
}
