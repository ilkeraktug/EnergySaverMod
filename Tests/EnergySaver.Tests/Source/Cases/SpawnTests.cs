using System.Collections.Generic;
using EnergySaverMod.Source.Core.Mod;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>What state a building is in right after it is built.</summary>
public static class SpawnTests
{
	static IEnumerable<object> StartsOff(TestContext t, params string[] defs)
	{
		PowerSupply();
		int x = 4;
		var built = new List<Building>();
		foreach (string def in defs)
		{
			if (DefDatabase<ThingDef>.GetNamedSilentFail(def) == null) { t.Info($"{def}: not in this game, left out"); continue; }
			built.Add(Build(def, C(x, PowerRow + 4)));
			x += 6;
		}
		yield return Wait.Ticks(30);
		foreach (Building b in built) t.Expect(!IsOn(b), $"{b.def.defName} should be switched off right after building");
	}

	static IEnumerable<object> StaysOn(TestContext t, params string[] defs)
	{
		PowerSupply();
		int x = 4;
		var built = new List<Building>();
		foreach (string def in defs)
		{
			if (DefDatabase<ThingDef>.GetNamedSilentFail(def) == null) { t.Info($"{def}: not in this game, left out"); continue; }
			built.Add(Build(def, C(x, PowerRow + 4)));
			x += 6;
		}
		yield return Wait.Ticks(30);
		foreach (Building b in built) t.Expect(IsOn(b), $"{b.def.defName} should stay switched on after building");
	}

	[EsTest("spawn.tables_start_off_1")]
	static IEnumerable<object> S1(TestContext t) => StartsOff(t, "ElectricSmelter", "ElectricSmithy", "ElectricStove", "TableMachining", "FabricationBench");

	[EsTest("spawn.tables_start_off_2")]
	static IEnumerable<object> S2(TestContext t) => StartsOff(t, "BiofuelRefinery", "ElectricCrematorium", "SubcoreEncoder", "HiTechResearchBench", "MechGestator");

	[EsTest("spawn.tailoring_bench_left_on", PassesWithoutMod = true, About = "It also works without power (half speed), so the mod should not touch it (user's decision 2026-11-29). Switched off, nothing ever switches it on again.")]
	static IEnumerable<object> S3(TestContext t) => StaysOn(t, "ElectricTailoringBench");

	[EsTest("spawn.multi_analyzer_starts_off", About = "The multi-analyzer is managed: off until someone researches next to it.")]
	static IEnumerable<object> S4(TestContext t) => StartsOff(t, "MultiAnalyzer");

	[EsTest("spawn.other_facilities_left_on", PassesWithoutMod = true, About = "Only the multi-analyzer among facility buildings is managed (user's decision 2026-11-29).")]
	static IEnumerable<object> S5(TestContext t) => StaysOn(t, "VitalsMonitor", "GeneBank", "GeneProcessor", "SleepAccelerator", "GravshipShieldGenerator");

	[EsTest("spawn.setting_off_leaves_tables_on", PassesWithoutMod = true)]
	static IEnumerable<object> S6(TestContext t)
	{
		EnerySaverModSettings.bShouldSpawnUnpowered = false;
		foreach (object o in StaysOn(t, "ElectricSmelter", "ElectricStove", "HiTechResearchBench")) yield return o;
	}

	[EsTest("spawn.reinstalled_table_starts_off")]
	static IEnumerable<object> S7(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		yield return Wait.Ticks(30);
		SetSwitchLikePlayer(table, true);
		IntVec3 cell = table.Position;
		MinifiedThing package = table.MakeMinified();
		yield return Wait.DrawnFrames(3);
		var inner = (Building)package.InnerThing;
		package.InnerThing = null; // take it out of the box, as installing does
		var again = (Building)GenSpawn.Spawn(inner, cell, CurMap);
		yield return Wait.DrawnFrames(3);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(again), "a reinstalled smelter should be switched off");
	}
}
