using System.Collections.Generic;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Power while colonists use (and stop using) work tables.</summary>
public static class WorkTests
{
	/// <summary>Build, bill, worker: powered while working, and (if managed) switched off when the bill is done.</summary>
	static IEnumerable<object> Cycle(TestContext t, string kind, bool offAfter)
	{
		PowerSupply();
		Building table = BuildTable(kind);
		var bill = (Bill_Production)AddBill(table, Job(kind).recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Job(kind).work);
		yield return WaitWorking(worker, table);
		yield return WaitAtBench(worker, table);
		yield return Wait.Ticks(10);
		t.Require(WorkingAt(worker, table) || bill.repeatCount == 0, "test setup: the job ended before it could be checked");
		if (WorkingAt(worker, table))
		{
			t.Expect(IsOn(table), $"{table.def.defName} switched on while a colonist works at it");
			t.Expect(Powered(table), $"{table.def.defName} powered while a colonist works at it");
			ExpectNoPowerIcon(t, table, "while a colonist works at it");
		}
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(worker, table), "the bill to be finished", 30000);
		yield return Wait.Ticks(30);
		ExpectNoPowerIcon(t, table, "idle after the bill");
		if (offAfter) t.Expect(!IsOn(table), $"{table.def.defName} switched off after the bill is done");
		else t.Expect(IsOn(table), $"{table.def.defName} still on after the bill is done (not managed)");
	}

	[EsTest("work.smelter_on_only_while_used")]
	static IEnumerable<object> W1(TestContext t) => Cycle(t, "smelter", true);

	[EsTest("work.smithy_on_only_while_used")]
	static IEnumerable<object> W2(TestContext t) => Cycle(t, "smithy", true);

	[EsTest("work.stove_on_only_while_used")]
	static IEnumerable<object> W3(TestContext t) => Cycle(t, "stove", true);

	[EsTest("work.tailoring_bench_used_with_power", PassesWithoutMod = true, About = "Built while the mod is active, the tailoring bench must still run powered (full speed).")]
	static IEnumerable<object> W4(TestContext t) => Cycle(t, "tailoring", false);

	/// <summary>Start a smelter job, interrupt it with <paramref name="interrupt"/>, expect the smelter switched off.</summary>
	static IEnumerable<object> Interrupted(TestContext t, System.Action<Pawn> interrupt, string how)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, table);
		t.Require(IsOn(table) || !Managed(table), "test setup: smelter not on while working");
		interrupt(worker);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(table), $"smelter switched off after the worker {how}");
	}

	[EsTest("work.off_when_worker_drafted")]
	static IEnumerable<object> I1(TestContext t) => Interrupted(t, Draft, "was drafted");

	[EsTest("work.off_when_worker_downed")]
	static IEnumerable<object> I2(TestContext t) => Interrupted(t, p => HealthUtility.DamageUntilDowned(p, false), "was downed");

	[EsTest("work.off_when_worker_killed")]
	static IEnumerable<object> I3(TestContext t) => Interrupted(t, p => p.Kill(null), "died");

	[EsTest("work.table_destroyed_mid_job", PassesWithoutMod = true, About = "The job's cleanup runs with a target that is gone; it must not throw.")]
	static IEnumerable<object> I4(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, table);
		table.Destroy(DestroyMode.Deconstruct);
		yield return Wait.Ticks(60);
		t.Expect(worker.CurJobDef != JobDefOf.DoBill, "worker still doing the bill of a destroyed table");
	}

	[EsTest("work.table_uninstalled_mid_job", PassesWithoutMod = true)]
	static IEnumerable<object> I5(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, table);
		table.MakeMinified();
		yield return Wait.Ticks(60);
		t.Expect(worker.CurJobDef != JobDefOf.DoBill, "worker still doing the bill of an uninstalled table");
	}
}
