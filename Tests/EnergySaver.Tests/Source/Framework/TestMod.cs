using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverTests.Framework;

public class EsTestMod : Mod
{
	public EsTestMod(ModContentPack content) : base(content)
	{
		if (!TestRunner.Enabled) return;
		Log.Message("[ESTest] -estest passed, test runner armed");
		new Harmony("ilkeraktug.EnergySaver.Tests").PatchAll(typeof(EsTestMod).Assembly);
	}
}

public class EsTestGameComponent : GameComponent
{
	public EsTestGameComponent(Game game) { }
	public override void GameComponentUpdate() => TestRunner.Update();
	public override void GameComponentTick() => TestRunner.Tick();
	public override void GameComponentOnGUI() => Arena.OnGui?.Invoke();
}

// ---------------------------------------------------------------- quiet, fast world (only patched when -estest)

[HarmonyPatch(typeof(Storyteller), nameof(Storyteller.StorytellerTick))]
static class NoStoryteller { static bool Prefix() => false; }

// The arena has no roofs and a full battery: in rain the battery short-circuits, explodes and burns the table next
// to it (all.use.FabricationBench on 1.5 and 1.6). Weather stays clear; Arena.Reset sets it.
[HarmonyPatch(typeof(WeatherDecider), nameof(WeatherDecider.WeatherDeciderTick))]
static class NoWeatherChange { static bool Prefix() => false; }

[HarmonyPatch(typeof(TickManager), nameof(TickManager.TickRateMultiplier), MethodType.Getter)]
static class FasterUltrafast
{
	static void Postfix(TickManager __instance, ref float __result)
	{
		if (__instance.CurTimeSpeed == TimeSpeed.Ultrafast) __result = TestRunner.SpeedMultiplier;
	}
}

// ---------------------------------------------------------------- job tracing (--trace)

[HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
static class TraceJobStart
{
	static void Postfix(Job newJob, Pawn ___pawn)
	{
		TestContext t = TestRunner.Current;
		if (t == null || !t.Tracing || newJob?.def == null || !Arena.Workers.Contains(___pawn)) return;
		t.Info($"JOB START {___pawn.LabelShort} {newJob.def.defName} A={newJob.targetA} B={newJob.targetB}");
	}
}

[HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.EndCurrentJob))]
static class TraceJobEnd
{
	static void Prefix(JobCondition condition, Pawn ___pawn, Pawn_JobTracker __instance)
	{
		TestContext t = TestRunner.Current;
		Job job = __instance.curJob;
		if (t == null || !t.Tracing || job == null || !Arena.Workers.Contains(___pawn)) return;
		t.Info($"JOB END   {___pawn.LabelShort} {job.def.defName} {condition}");
	}
}

// Any error the game logs while a test runs makes that test ERROR (an exception in the mod must never hide behind a PASS).
[HarmonyPatch(typeof(Log), nameof(Log.Error), new[] { typeof(string) })]
static class CaptureGameErrors
{
	static void Postfix(string text)
	{
		TestContext t = TestRunner.Current;
		if (t == null || text == null || text.StartsWith("[ESTest]")) return;
		foreach (string known in t.ToleratedErrors)
			if (text.Contains(known)) { t.ToleratedErrorCount++; return; }
		int end = text.IndexOf((char)10);
		string first = (end < 0 ? text : text.Substring(0, end)).TrimEnd();
		t.GameErrors.Add(first.Length > 300 ? first.Substring(0, 300) : first);
	}
}

// ---------------------------------------------------------------- who destroys a building the test still needs

/// <summary>
/// A test sets <see cref="Thing"/>; if anything but the test itself damages or destroys it, the test log gets
/// when, how and the stack (the fabrication bench once vanished mid-bill on 1.5 and 1.6 with no error logged).
/// </summary>
public static class DestroyWatch
{
	public static Thing Thing;
	public static bool Damaged;

	public static void Report(string what)
	{
		TestContext t = TestRunner.Current;
		if (t == null) return;
		string stack = string.Join(" <- ", new System.Diagnostics.StackTrace(2, false).GetFrames()
			.Take(14).Select(f => f.GetMethod()).Where(m => m != null).Select(m => $"{m.DeclaringType?.Name}.{m.Name}"));
		t.Info($"WATCHED {Thing.def.defName} {what} at tick {Find.TickManager.TicksGame}: {stack}");
	}
}

[HarmonyPatch(typeof(Thing), nameof(Thing.Destroy))]
static class WatchDestroy
{
	static void Prefix(Thing __instance, DestroyMode mode)
	{
		if (DestroyWatch.Thing == null || __instance != DestroyWatch.Thing || __instance.Destroyed) return;
		DestroyWatch.Report($"destroyed ({mode}, hp {__instance.HitPoints})");
		DestroyWatch.Thing = null;
	}
}

[HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
static class WatchDamage
{
	static void Prefix(Thing __instance, DamageInfo dinfo)
	{
		if (DestroyWatch.Thing == null || __instance != DestroyWatch.Thing || DestroyWatch.Damaged) return;
		DestroyWatch.Damaged = true; // the first hit says what happened; a fire hits every few ticks
		DestroyWatch.Report($"damaged ({dinfo.Def?.defName} {dinfo.Amount} by {dinfo.Instigator?.LabelShort ?? "nothing"}, hp {__instance.HitPoints})");
	}
}
