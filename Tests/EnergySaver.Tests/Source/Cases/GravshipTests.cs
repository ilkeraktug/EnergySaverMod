using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EnergySaverMod.Source.Core.Container;
using EnergySaverTests.Framework;
using HarmonyLib;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>
/// Odyssey: benches on a gravship that takes off and lands. Taking off despawns every building on the ship (the game
/// switches a despawned building on again) and landing spawns them anew. Called through reflection: 1.5 has no gravships.
/// </summary>
public static class GravshipTests
{
	static Type T(string name) => AccessTools.TypeByName(name);

	/// <summary>Calls a game method; on an exception the test log gets the game's own stack, not just the reflection wrapper.</summary>
	static object Call(TestContext t, string what, MethodInfo m, object target, object[] args)
	{
		t.Require(m != null, $"test setup: {what} not found");
		try { return m.Invoke(target, args); }
		catch (TargetInvocationException e)
		{
			t.Info($"{what} threw: {e.InnerException}");
			t.Require(false, $"test setup: {what} threw {e.InnerException?.GetType().Name}");
			return null;
		}
	}

	/// <summary>The game's own take-off (pack the ship, remove it from the map) and landing, without the cutscenes.</summary>
	static IEnumerable<object> Fly(TestContext t, Building engine, IntVec3 landingRoot, Action<object> landed)
	{
		AccessTools.Method(engine.GetType(), "ForceSubstructureDirty")?.Invoke(engine, null);
		var valid = AccessTools.Property(engine.GetType(), "ValidSubstructure")?.GetValue(engine) as System.Collections.IEnumerable;
		var cells = valid?.Cast<object>().ToList();
		t.Info($"engine at {engine.Position}: valid substructure {cells?.Count.ToString() ?? "?"} cells, foundation at engine {AccessTools.Method(typeof(TerrainGrid), "FoundationAt", new[] { typeof(IntVec3) })?.Invoke(CurMap.terrainGrid, new object[] { engine.Position })}");
		object gravship = Call(t, "GenerateGravship", AccessTools.Method(T("RimWorld.GravshipUtility"), "GenerateGravship"), null, new object[] { engine });
		t.Require(gravship != null, "test setup: no gravship generated");
		if (engine.Spawned)
		{
			object controller = Find.World.components.First(c => c.GetType().Name == "WorldComponent_GravshipController");
			Call(t, "RemoveGravshipFromMap", AccessTools.Method(controller.GetType(), "RemoveGravshipFromMap"), controller, new object[] { engine });
		}
		t.Require(!engine.Spawned, "test setup: the grav engine is still on the map after take-off");
		// in flight: the game's switch reset for despawned buildings runs once per frame
		yield return Wait.DrawnFrames(3);
		yield return Wait.Ticks(30);

		MethodInfo place = AccessTools.Method(T("RimWorld.GravshipPlacementUtility"), "PlaceGravshipInMap");
		object[] args = place.GetParameters().Length == 4 ? new object[] { gravship, landingRoot, CurMap, null } : new object[] { gravship, landingRoot, CurMap };
		Call(t, "PlaceGravshipInMap", place, null, args);
		FlushPower();
		landed(gravship);
	}

	static Building Find1(string defName) =>
		CurMap.listerBuildings.allBuildingsColonist.FirstOrDefault(b => b.def.defName == defName && Rect.Contains(b.Position));

	[EsTest("gravship.benches_after_landing", About = "Benches flown on a gravship: still off while idle after landing, settings kept, " +
	                                                  "'Allow Use Building' off kept, and powered again only while someone works there.")]
	static IEnumerable<object> G1(TestContext t)
	{
		if (T("RimWorld.GravshipUtility") == null || ModLister.GetActiveModWithIdentifier("Ludeon.RimWorld.Odyssey") == null) t.Skip("Odyssey not active");

		// the ship: substructure, engine, thruster, pilot console, conduit, battery, a smithy and a stove with "Allow Use Building" off
		MethodInfo setFoundation = AccessTools.Method(typeof(TerrainGrid), "SetFoundation");
		TerrainDef substructure = DefDatabase<TerrainDef>.GetNamed("Substructure");
		foreach (IntVec3 c in R(2, 22, 15, 9))
		{
			// substructure goes on natural ground, not on the arena's concrete floor
			while (CurMap.terrainGrid.UnderTerrainAt(c) != null) CurMap.terrainGrid.RemoveTopLayer(c, false);
			Call(t, "SetFoundation", setFoundation, CurMap.terrainGrid, new object[] { c, substructure });
		}
		Building engine = Build("GravEngine", C(4, 28));
		Build("SmallThruster", C(16, 26));
		Build("PilotConsole", C(4, 24)); // the launch direction comes from the pilot console
		for (int x = 2; x <= 16; x++) Build("PowerConduit", C(x, 23));
		Build("Battery", C(8, 24)).GetComp<CompPowerBattery>().SetStoredEnergyPct(1f);
		Building smithy = Build("ElectricSmithy", C(12, 25)); // next to the conduit: ship parts nearer to it would take its power connection
		Building stove = Build("ElectricStove", C(8, 29));
		yield return Wait.Ticks(30);
		ClickForbid(t, stove);
		t.Require(Managed(smithy) && !IsOn(smithy), "test setup: smithy not managed and off before take-off");
		t.Require(smithy.GetComp<CompPowerTrader>().PowerNet?.CurrentStoredEnergy() > 0, "test setup: smithy not on the battery's power net before take-off");
		t.Require(!FlickableContainer.GetIsAllowed(stove) && !IsOn(stove), "test setup: stove not forbidden and off before take-off");

		bool didLand = false;
		foreach (object o in Fly(t, engine, engine.Position + new IntVec3(20, 0, 0), _ => didLand = true)) yield return o;
		t.Require(didLand, "test setup: the ship never landed");
		yield return Wait.DrawnFrames(3);
		yield return Wait.Ticks(60);

		smithy = Find1("ElectricSmithy");
		stove = Find1("ElectricStove");
		t.Require(smithy != null && stove != null, "test setup: the benches did not land in the arena");
		t.Info($"landed: engine {Find1("GravEngine")?.Position}, smithy {smithy.Position} ({PowerState(smithy)}), stove {stove.Position} ({PowerState(stove)})");
		t.Require(smithy.GetComp<CompPowerTrader>().PowerNet?.CurrentStoredEnergy() > 0, "test setup: landed smithy not on the battery's power net");

		t.Expect(Managed(smithy), "'Allow Switch Power' lost in flight");
		t.Expect(!IsOn(smithy), "idle smithy switched on after landing");
		ExpectNoPowerIcon(t, smithy, "on standby after landing");
		t.Expect(!FlickableContainer.GetIsAllowed(stove), "'Allow Use Building' lost in flight");
		t.Expect(!IsOn(stove), "forbidden stove switched on after landing");

		// and it still works: on while a colonist works there, off afterwards
		var bill = (Bill_Production)AddBill(smithy, Job("smithy").recipe);
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Smithing);
		yield return WaitAtBench(worker, smithy);
		yield return Wait.Ticks(10);
		t.Require(WorkingAt(worker, smithy), "test setup: the job ended before it could be checked");
		t.Expect(IsOn(smithy) && Powered(smithy), $"landed smithy not powered while used ({PowerState(smithy)})");
		ExpectNoPowerIcon(t, smithy, "while used after landing");
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(worker, smithy), "the bill to be finished", 30000);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(smithy), "landed smithy switched off after the bill");
	}
}
