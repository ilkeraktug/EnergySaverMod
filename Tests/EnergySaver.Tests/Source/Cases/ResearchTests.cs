using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EnergySaverTests.Framework;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Hi-tech research bench, multi-analyzer, item analysis.</summary>
public static class ResearchTests
{
	[EsTest("research.bench_on_only_while_used")]
	static IEnumerable<object> R1(TestContext t)
	{
		PowerSupply();
		Building bench = ResearchBench();
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Research);
		yield return WaitAtBench(worker, bench);
		yield return Wait.Ticks(30);
		t.Expect(IsOn(bench) && Powered(bench), "hi-tech bench powered while a colonist researches");
		Draft(worker);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(bench), "hi-tech bench switched off after research stops");
	}

	[EsTest("research.multi_analyzer_on_only_while_researching", About = "The mod's multi-analyzer switching: on while the linked bench is used, off afterwards.")]
	static IEnumerable<object> R2(TestContext t)
	{
		PowerSupply();
		Building bench = ResearchBench();
		Building analyzer = MultiAnalyzer();
		yield return Wait.Ticks(30);
		RequireLinked(t, bench, analyzer);
		Pawn worker = Worker(Research);
		yield return WaitAtBench(worker, bench);
		yield return Wait.Ticks(30);
		t.Expect(IsOn(analyzer), "multi-analyzer on while researching");
		Draft(worker);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(analyzer), "multi-analyzer switched off after research stops");
	}

	[EsTest("research.multi_analyzer_shared_by_two_benches", About = "One researcher leaving must not cut the analyzer of the other; the last one leaving switches it off.")]
	static IEnumerable<object> R3(TestContext t)
	{
		PowerSupply();
		Building a = ResearchBench(9);
		Building analyzer = MultiAnalyzer(14);
		Building b = ResearchBench(19);
		yield return Wait.Ticks(30);
		RequireLinked(t, a, analyzer);
		RequireLinked(t, b, analyzer);
		Pawn first = Worker(Research, 2, 2);
		Pawn second = Worker(Research, 4, 2);
		yield return Wait.Until(() => first.CurJobDef == JobDefOf.Research && second.CurJobDef == JobDefOf.Research, "both colonists to research", 3000);
		yield return Wait.Ticks(600);
		t.Require(first.CurJobDef == JobDefOf.Research && second.CurJobDef == JobDefOf.Research, "test setup: a researcher stopped early");
		Draft(first);
		yield return Wait.Ticks(30);
		t.Expect(IsOn(analyzer), "multi-analyzer stays on while the second colonist still researches");
		Draft(second);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(analyzer), "multi-analyzer switched off after the last researcher left");
	}

	[EsTest("research.multi_analyzer_off_when_bench_destroyed_mid_research", About = "The bench disappearing mid-job must still release the analyzer.")]
	static IEnumerable<object> R4(TestContext t)
	{
		PowerSupply();
		Building bench = ResearchBench();
		Building analyzer = MultiAnalyzer();
		yield return Wait.Ticks(30);
		RequireLinked(t, bench, analyzer);
		Pawn worker = Worker(Research);
		yield return WaitAtBench(worker, bench);
		bench.Destroy(DestroyMode.Deconstruct);
		yield return Wait.Ticks(60);
		t.Expect(!IsOn(analyzer), "multi-analyzer switched off after its only bench was destroyed");
	}

	[EsTest("research.project_needing_multi_analyzer_needs_it", PassesWithoutMod = true, About = "A powered hi-tech bench without a multi-analyzer must not accept projects that require one.")]
	static IEnumerable<object> R5(TestContext t)
	{
		PowerSupply();
		var bench = (Building_ResearchBench)Build("HiTechResearchBench", C(10, PowerRow + 4));
		yield return Wait.Ticks(30);
		SetSwitchLikePlayer(bench, true);
		yield return WaitPowered(bench);
		t.Info(PowerState(bench));
		t.Require(Powered(bench), "test setup: bench not powered");
		ThingDef analyzerDef = Def("MultiAnalyzer");
		var needing = DefDatabase<ResearchProjectDef>.AllDefsListForReading
			.Where(p => p.requiredResearchFacilities != null && p.requiredResearchFacilities.Contains(analyzerDef)).ToList();
		t.Require(needing.Count > 0, "test setup: no project requires the multi-analyzer");
		var accepted = needing.Where(p => p.CanBeResearchedAt(bench, false)).Select(p => p.defName).ToList();
		t.Expect(accepted.Count == 0, $"bench without multi-analyzer accepts {accepted.Count}/{needing.Count} projects that require it, e.g. {string.Join(", ", accepted.Take(3))}");
	}

	[EsTest("research.colonist_skips_project_needing_missing_analyzer", PassesWithoutMod = true, About = "Same as above, through the colonist's work: no multi-analyzer, no research on such a project.")]
	static IEnumerable<object> R6(TestContext t)
	{
		PowerSupply();
		var bench = (Building_ResearchBench)Build("HiTechResearchBench", C(10, PowerRow + 4));
		ThingDef analyzerDef = Def("MultiAnalyzer");
		ResearchProjectDef project = DefDatabase<ResearchProjectDef>.AllDefsListForReading
			.Where(p => !p.IsFinished && p.techprintCount == 0 && p.requiredResearchFacilities != null && p.requiredResearchFacilities.Contains(analyzerDef))
			.OrderBy(p => p.defName, System.StringComparer.Ordinal).First();
		StartProject(project);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Research);
		bool worked = false;
		foreach (object o in Watch(worker, bench, () => worked = true)) yield return o;
		t.Expect(!worked, $"colonist researches {project.defName} without the multi-analyzer it requires");
	}

	[EsTest("research.item_analysis_powers_bench", About = "Analyzing an item (signal chips etc.) at a bench switches it on, and off afterwards.")]
	static IEnumerable<object> R7(TestContext t)
	{
		if (!ModsConfig.BiotechActive) t.Skip("Biotech not active");
		PowerSupply();
		Building bench = Build("HiTechResearchBench", C(10, PowerRow + 4));
		Building analyzer = MultiAnalyzer();
		Thing chip = Spawn(Def("SignalChip"), 1, C(10, 8));
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Research);
		// signal chips can only be analyzed by a mechanitor
		worker.health.AddHediff(HediffDefOf.MechlinkImplant, worker.health.hediffSet.GetBrain());
		SetSwitchLikePlayer(analyzer, false);
		// the right-click option the player uses (it searches a bench through the method the mod replaces)
		var options = chip.TryGetComp<CompAnalyzable>().CompFloatMenuOptions(worker).ToList();
		t.Info("options: " + string.Join(" | ", options.Select(o => o.Label)));
		FloatMenuOption analyze = options.FirstOrDefault(o => o.action != null);
		t.Require(analyze != null, "test setup: no usable 'analyze' option");
		analyze.action();
		yield return Wait.Ticks(5);
		t.Require(worker.CurJobDef == JobDefOf.AnalyzeItem, "test setup: analyze job did not start");
		t.Expect(IsOn(bench), "bench switched on for item analysis");
		t.Expect(IsOn(analyzer), "multi-analyzer on for item analysis");
		Draft(worker);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(bench), "bench switched off after item analysis stops");
		t.Expect(!IsOn(analyzer), "multi-analyzer switched off after item analysis stops");
	}

	// ---------- StudyUtility.TryFindResearchBench, which the mod replaces ----------

	static Building_ResearchBench FindBench(Pawn pawn)
	{
		MethodInfo find = AccessTools.Method(typeof(StudyUtility), "TryFindResearchBench");
		var args = new object[] { pawn, null };
		find.Invoke(null, args);
		return (Building_ResearchBench)args[1];
	}

	static IEnumerable<object> Finder(TestContext t, System.Action<Building> prepare, bool expectFound, string what)
	{
		PowerSupply();
		Building bench = Build("HiTechResearchBench", C(10, PowerRow + 4));
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Research);
		Draft(worker);
		t.Require(bench.GetComp<CompPowerTrader>().PowerNet != null, "test setup: bench not connected to the power net");
		prepare(bench);
		yield return Wait.Ticks(30);
		t.Info(PowerState(bench));
		t.Expect((FindBench(worker) != null) == expectFound, what);
	}

	[EsTest("research.finder_takes_switched_off_bench_with_power")]
	static IEnumerable<object> F1(TestContext t) => Finder(t, b => SetSwitchLikePlayer(b, false), true, "a bench the mod switched off (power available) is offered for item study");

	[EsTest("research.finder_skips_bench_without_power", PassesWithoutMod = true)]
	static IEnumerable<object> F3(TestContext t) => Finder(t, _ =>
	{
		KeepBatteriesFull = false;
		foreach (Building b in CurMap.listerBuildings.allBuildingsColonist.ToList())
			b.GetComp<CompPowerBattery>()?.SetStoredEnergyPct(0f);
	}, false, "a bench whose net has no energy is offered for item study");
}
