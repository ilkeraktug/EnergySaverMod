using System.Collections.Generic;
using EnergySaverMod.Source.Core.Container;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>
/// Power marks (decided 2026-12-01, Steam report "always the energy missing logo"): the mark answers "can my colonists
/// use this right now?". A bench the mod switched off because nobody needs it is on standby: no "switched off" mark,
/// and "needs power" only when it could not get power. Forbidden and switched off by the player keep their marks.
/// </summary>
public static class IconTests
{
	static Building Smithy() => BuildTable("smithy");

	[EsTest("icon.standby_has_no_mark", About = "An idle bench the mod switched off, on a grid that can power it: no power mark at all.")]
	static IEnumerable<object> I1(TestContext t)
	{
		PowerSupply();
		Building smithy = Smithy();
		yield return Wait.Ticks(120);
		t.Require(Managed(smithy) && !IsOn(smithy), "test setup: smithy not managed and switched off");
		t.Expect(PowerIcons(smithy) == "", $"standby smithy shows the {PowerIcons(smithy)} icon");
	}

	[EsTest("icon.needs_power_when_grid_cannot_power_it", About = "Battery empty, no generator: the idle bench gets the 'needs power' mark; " +
	                                                               "it goes away again once the battery has power.")]
	static IEnumerable<object> I2(TestContext t)
	{
		KeepBatteriesFull = false;
		Building battery = PowerSupply();
		Building smithy = Smithy();
		yield return Wait.Ticks(60);
		t.Require(!IsOn(smithy) && PowerIcons(smithy) == "", $"test setup: smithy not on standby without marks ({PowerIcons(smithy)})");

		battery.GetComp<CompPowerBattery>().SetStoredEnergyPct(0f);
		yield return Wait.Until(() => PowerIcons(smithy) != "", "a mark on the smithy of an empty grid", 300);
		t.Expect(PowerIcons(smithy) == "needs-power", $"empty grid: expected the needs-power icon, got [{PowerIcons(smithy)}]");
		t.Expect(!Usable(smithy), "test setup check: smithy usable on an empty grid");

		battery.GetComp<CompPowerBattery>().SetStoredEnergyPct(1f);
		yield return Wait.Until(() => PowerIcons(smithy) == "", "the mark to go once the battery is full", 300);
		t.Expect(PowerIcons(smithy) == "", $"charged grid: smithy still shows [{PowerIcons(smithy)}]");
	}

	[EsTest("icon.needs_power_when_not_connected", About = "A managed bench with no power connection cannot be used: 'needs power', not 'switched off'.")]
	static IEnumerable<object> I3(TestContext t)
	{
		Building smithy = Smithy(); // no conduit, no battery
		yield return Wait.Ticks(120);
		t.Require(Managed(smithy) && !IsOn(smithy), "test setup: smithy not managed and switched off");
		t.Expect(PowerIcons(smithy) == "needs-power", $"unconnected smithy: expected the needs-power icon, got [{PowerIcons(smithy)}]");
	}

	[EsTest("icon.player_switched_off_keeps_vanilla_mark", PassesWithoutMod = true, About = "'Allow Switch Power' off and switched off by the player: the game's own 'switched off' mark.")]
	static IEnumerable<object> I4(TestContext t)
	{
		PowerSupply();
		Building smithy = Smithy();
		yield return Wait.Ticks(30);
		if (HasSwitchButton(smithy)) ClickSwitchPower(t, smithy);
		t.Require(!Managed(smithy), "test setup: smithy still managed");
		SetSwitchLikePlayer(smithy, false);
		yield return Wait.Ticks(120);
		t.Expect(PowerIcons(smithy) == "switched-off", $"switched off by the player: expected the switched-off icon, got [{PowerIcons(smithy)}]");
	}

	[EsTest("icon.forbidden_shows_only_forbidden_mark", About = "'Allow Use Building' off: the forbidden mark, no power mark next to it.")]
	static IEnumerable<object> I5(TestContext t)
	{
		PowerSupply();
		Building smithy = Smithy();
		yield return Wait.Ticks(30);
		ClickForbid(t, smithy);
		yield return Wait.Ticks(120);
		t.Expect(FlickableContainer.StateOf(Flick(smithy)).ForbidOverlay.HasValue, "no forbidden mark");
		t.Expect(PowerIcons(smithy) == "", $"forbidden smithy also shows the {PowerIcons(smithy)} icon");
	}

	[EsTest("icon.in_use_then_standby", About = "While used no mark; after the bill, back on standby, still no mark.")]
	static IEnumerable<object> I6(TestContext t)
	{
		PowerSupply();
		Building smithy = Smithy();
		var bill = (Bill_Production)AddBill(smithy, Job("smithy").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Smithing);
		yield return WaitAtBench(worker, smithy);
		yield return Wait.Ticks(10);
		if (WorkingAt(worker, smithy)) ExpectNoPowerIcon(t, smithy, "while used");
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(worker, smithy), "the bill to be finished", 30000);
		yield return Wait.Ticks(120);
		t.Require(!IsOn(smithy), "test setup: smithy not switched off after the bill");
		ExpectNoPowerIcon(t, smithy, "on standby after the bill");
	}
}
