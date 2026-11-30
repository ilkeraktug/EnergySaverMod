using System.Collections.Generic;
using System.Linq;
using EnergySaverMod.Source.Core.Mod;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Which buttons a selected building shows.</summary>
public static class GizmoTests
{
	[EsTest("gizmo.managed_table_buttons")]
	static IEnumerable<object> G1(TestContext t)
	{
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(1);
		t.Expect(HasSwitchButton(table), "no 'Allow Switch Power' button");
		t.Expect(HasForbidButton(table), "no 'Allow Use Building' button");
		t.Expect(!HasVanillaPowerButton(table), "the game's power button is shown although hidden in the settings");
	}

	[EsTest("gizmo.setting_keeps_vanilla_power_button")]
	static IEnumerable<object> G2(TestContext t)
	{
		EnerySaverModSettings.bShouldHideTogglePower = false;
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(1);
		t.Expect(HasSwitchButton(table), "no 'Allow Switch Power' button");
		t.Expect(HasVanillaPowerButton(table), "the game's power button is missing");
	}

	[EsTest("gizmo.tailoring_bench_keeps_vanilla_power_button")]
	static IEnumerable<object> G3(TestContext t)
	{
		Building table = BuildTable("tailoring");
		yield return Wait.Ticks(1);
		t.Expect(HasVanillaPowerButton(table), "the game's power button is missing");
		t.Expect(HasSwitchButton(table), "no 'Allow Switch Power' button (opt-in for this bench)");
		t.Expect(!Managed(table), "the tailoring bench should not be switched by default");
	}

	[EsTest("gizmo.other_facilities_untouched", PassesWithoutMod = true, About = "Vitals monitor, gene bank... are not managed: they must keep the game's power button and get no 'Allow Switch Power'.")]
	static IEnumerable<object> G4(TestContext t)
	{
		int x = 4;
		var built = new List<Building>();
		foreach (string def in new[] { "VitalsMonitor", "GeneBank", "GeneProcessor", "SleepAccelerator", "GravshipShieldGenerator" })
		{
			if (DefDatabase<ThingDef>.GetNamedSilentFail(def) == null) continue;
			built.Add(Build(def, C(x, PowerRow + 4)));
			x += 6;
		}
		yield return Wait.Ticks(1);
		foreach (Building b in built)
		{
			t.Expect(HasVanillaPowerButton(b), $"{b.def.defName}: the game's power button is gone");
			t.Expect(!HasSwitchButton(b), $"{b.def.defName}: got an 'Allow Switch Power' button");
		}
	}

	[EsTest("gizmo.unpowered_and_fueled_benches_untouched", PassesWithoutMod = true)]
	static IEnumerable<object> G5(TestContext t)
	{
		var built = new[] { Build("SimpleResearchBench", C(5, 24)), Build("HandTailoringBench", C(12, 24)), Build("FueledStove", C(19, 24)) };
		yield return Wait.Ticks(1);
		foreach (Building b in built)
			t.Expect(!HasSwitchButton(b) && !HasForbidButton(b), $"{b.def.defName} has energy saver buttons");
	}

	[EsTest("gizmo.no_buttons_on_other_factions_building", PassesWithoutMod = true, About = "A building that is not the player's must not offer the mod's toggles.")]
	static IEnumerable<object> G6(TestContext t)
	{
		Faction other = Find.FactionManager.AllFactions.First(f => !f.IsPlayer && !f.Hidden);
		Building table = Build("ElectricSmelter", TableCell, other);
		yield return Wait.Ticks(1);
		t.Expect(!HasSwitchButton(table), "'Allow Switch Power' on another faction's smelter");
		t.Expect(!HasForbidButton(table), "'Allow Use Building' on another faction's smelter");
	}

	[EsTest("gizmo.switching_off_management_does_not_strand_table", About = "Built tables start off. Turning 'Allow Switch Power' off must not leave one that is off with no way to turn it on.")]
	static IEnumerable<object> G7(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(30);
		ClickSwitchPower(t, table);
		yield return Wait.Ticks(30);
		t.Require(!Managed(table), "test setup: still managed");
		t.Expect(IsOn(table) || HasVanillaPowerButton(table), "smelter is off, unmanaged, and has no power button");
	}

	[EsTest("gizmo.unmanaged_table_left_alone_by_work")]
	static IEnumerable<object> G8(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		var bill = (Bill_Production)AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(30);
		ClickSwitchPower(t, table);
		SetSwitchLikePlayer(table, true);
		Pawn worker = Worker(Crafting);
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(worker, table), "the bill to be finished", 30000);
		yield return Wait.Ticks(30);
		t.Expect(IsOn(table), "an unmanaged smelter was switched off after work");
	}
}
