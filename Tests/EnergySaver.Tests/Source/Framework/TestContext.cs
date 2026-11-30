using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace EnergySaverTests.Framework;

public class TestContext
{
	public readonly TestCase Case;
	public readonly List<string> Failures = new();
	public readonly List<string> Notes = new();
	/// <summary>Errors the game logged while this test ran (Log.Error). Any of them makes the test ERROR.</summary>
	public readonly List<string> GameErrors = new();
	/// <summary>Known errors of other mods (or of a test-built game object) this test tolerates (text fragments). Matching errors are counted and
	/// reported as a note instead of failing the test. Never use this for errors of Energy Saver.</summary>
	public readonly List<string> ToleratedErrors = new();
	public int ToleratedErrorCount;
	private readonly int startTick;
	private readonly List<(string name, Func<int> fn, int last)> trackers = new();

	/// <summary>While true, job starts/ends and tracked counts are written to results.txt.</summary>
	public bool Tracing { get; private set; }

	public TestContext(TestCase c)
	{
		Case = c;
		startTick = Find.TickManager?.TicksGame ?? 0;
	}

	public int TicksElapsed => (Find.TickManager?.TicksGame ?? 0) - startTick;

	// ---------- assertions (record + keep going) ----------
	public void Fail(string msg)
	{
		if (Failures.Count == 0) { LogWorkers(); LogTables(); }
		Failures.Add(msg);
	}

	/// <summary>On the first failed check: what each worker is doing and what job it would pick right now, so
	/// "the mod blocked the work" can be told apart from "the colonist was busy with something else".</summary>
	private void LogWorkers()
	{
		try
		{
			foreach (Pawn p in Arena.Workers)
				Info($"worker {p.LabelShort}: job={p.CurJobDef?.defName ?? "none"} jobAge={(p.CurJob == null ? -1 : Find.TickManager.TicksGame - p.CurJob.startTick)} " +
				     $"pos={p.Position} drafted={p.Drafted} lord={p.GetLord()?.LordJob?.GetType().Name ?? "none"} " +
				     $"mental={p.MentalStateDef?.defName ?? "none"} schedule={p.timetable?.CurrentAssignment?.defName ?? "?"} " +
				     $"wouldDo={Describe(p.thinker?.MainThinkNodeRoot?.TryIssueJobPackage(p, default).Job)} ");
		}
		catch (Exception e) { Info("worker state unavailable: " + e.Message); }
	}

	/// <summary>Per bill table in the arena: usable, power, and why each worker's bill work giver refuses it.</summary>
	private void LogTables()
	{
		try
		{
			var reason = HarmonyLib.AccessTools.Property(typeof(Verse.AI.JobFailReason), "Reason");
			foreach (Building b in Arena.CurMap.listerBuildings.allBuildingsColonist)
			{
				if (b is not Building_WorkTable table || !Arena.Rect.Contains(b.Position)) continue;
				var power = b.GetComp<CompPowerTrader>();
				var flick = b.GetComp<CompFlickable>();
				Info($"table {b.def.defName}: usable={table.CurrentlyUsableForBills()} afterFueling={table.UsableForBillsAfterFueling()} " +
				     $"switch={flick?.SwitchIsOn.ToString() ?? "-"} powerOn={power?.PowerOn.ToString() ?? "-"} net={(power?.PowerNet == null ? "none" : power.PowerNet.CurrentStoredEnergy().ToString("F0") + "Wd")} " +
				     $"bills={string.Join(",", System.Linq.Enumerable.Select(table.BillStack.Bills, x => $"{x.recipe.defName}(suspended={x.suspended},canDo={x.ShouldDoNow()})"))}");
				foreach (Pawn p in Arena.Workers)
					foreach (WorkGiverDef g in DefDatabase<WorkGiverDef>.AllDefsListForReading)
					{
						if (g.fixedBillGiverDefs == null || !g.fixedBillGiverDefs.Contains(b.def) || p.WorkTypeIsDisabled(g.workType)) continue;
						Verse.AI.JobFailReason.Clear();
						bool has = ((WorkGiver_Scanner)g.Worker).HasJobOnThing(p, b, false);
						Info($"  {p.LabelShort} {g.defName} (priority {p.workSettings?.GetPriority(g.workType)}): hasJob={has} reason={reason?.GetValue(null) ?? "?"}");
					}
			}
			foreach (Thing t in Arena.CurMap.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
				if (Arena.Rect.Contains(t.Position))
					Info($"  item {t.def.defName} x{t.stackCount} at {t.Position} forbidden={t.IsForbidden(Faction.OfPlayer)} reservedBy={Arena.CurMap.reservationManager.FirstRespectedReserver(t, Arena.Workers.Count > 0 ? Arena.Workers[0] : null)?.LabelShort ?? "none"}");
		}
		catch (Exception e) { Info("table state unavailable: " + e.Message); }
	}

	private static string Describe(Verse.AI.Job job) => job == null ? "none" : $"{job.def.defName}(A={job.targetA}{Where(job.targetA)},B={job.targetB},count={job.count})";

	private static string Where(Verse.LocalTargetInfo t) => t.HasThing && t.Thing.Spawned ? $" x{t.Thing.stackCount} at {t.Thing.Position}" : "";

	public bool Expect(bool condition, string msg)
	{
		if (!condition) Fail(msg);
		return condition;
	}

	public bool ExpectEq(int expected, int actual, string what) =>
		Expect(expected == actual, $"{what}: expected {Fmt(expected)}, got {Fmt(actual)}");

	public bool ExpectAtMost(int max, int actual, string what) =>
		Expect(actual <= max, $"{what}: expected at most {Fmt(max)}, got {Fmt(actual)}");

	/// <summary>Fail and stop this test right now (for broken preconditions).</summary>
	public void Require(bool condition, string msg)
	{
		if (condition) return;
		Fail(msg);
		throw new AssertAbort(msg);
	}

	public void Skip(string reason) => throw new SkipException(reason);

	public void Note(string msg) => Notes.Add(msg);

	public void Info(string msg)
	{
		TestRunner.Write($"    [t+{TicksElapsed}] {msg}");
	}

	private static string Fmt(int v) => v == int.MaxValue ? "∞" : v.ToString();

	// ---------- tracing for repro ----------
	public void StartTrace() { Tracing = true; Info("trace on"); }
	public void StopTrace() { Tracing = false; trackers.Clear(); }

	/// <summary>Log whenever the value changes (checked every tick while tracing).</summary>
	public void Track(string name, Func<int> fn)
	{
		int v = fn();
		trackers.Add((name, fn, v));
		Info($"{name} = {Fmt(v)}");
	}

	public void SampleTrackers()
	{
		if (!Tracing) return;
		for (int i = 0; i < trackers.Count; i++)
		{
			var (name, fn, last) = trackers[i];
			int v;
			try { v = fn(); } catch { continue; }
			if (v == last) continue;
			trackers[i] = (name, fn, v);
			Info($"{name}: {Fmt(last)} -> {Fmt(v)}");
		}
	}
}
