using System.Collections.Generic;
using System.IO;
using System.Linq;
using EnergySaverTests.Framework;
using RimWorld;
using UnityEngine;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>
/// Scenes for looking at the mod by hand (Tests/open-demo.bat) and for screenshots.
/// "demo." tests only run when the filter names them.
/// </summary>
public static class DemoTests
{
	static Building smelter, bench, analyzer, monitor;

	static void Scene()
	{
		PowerSupply();
		smelter = Build("ElectricSmelter", C(6, 22));
		Building smithy = Build("ElectricSmithy", C(12, 22));
		Building stove = Build("ElectricStove", C(6, 27));
		Building tailor = Build("ElectricTailoringBench", C(12, 27));
		bench = Build("HiTechResearchBench", C(21, 22));
		analyzer = MultiAnalyzer(27);
		monitor = Build("VitalsMonitor", C(31, 22));
		StartProject(PlainProject(bench));
		((Bill_Production)AddBill(smelter, "ExtractMetalFromSlag", 4, 8)).repeatCount = 20;
		((Bill_Production)AddBill(smithy, "Make_MeleeWeapon_Knife", 8, 8)).repeatCount = 20;
		((Bill_Production)AddBill(stove, "CookMealSimple", 12, 8)).repeatCount = 20;
		((Bill_Production)AddBill(tailor, "Make_Apparel_TribalA", 16, 8)).repeatCount = 20;
		Find.CameraDriver.SetRootPosAndSize(C(18, 24).ToVector3Shifted(), 14f);
	}

	[EsTest("demo.workshop", PassesWithoutMod = true, About = "Electric tables with bills, a research corner and three colonists. For looking at the mod by hand.")]
	static IEnumerable<object> Workshop(TestContext t)
	{
		Scene();
		yield return Wait.Ticks(30);
		Worker(Smithing, 2, 2);
		Worker(Cooking, 4, 2);
		Worker(Research, 6, 2);
	}

	[EsTest("demo.screenshots", PassesWithoutMod = true, About = "Saves screenshots of the buttons on a smelter, research bench and vitals monitor, and of the settings, to ESTests/shots.")]
	static IEnumerable<object> Screenshots(TestContext t)
	{
		Scene();
		yield return Wait.Ticks(30);
		string dir = Path.Combine(TestRunner.OutputDir, "shots");
		Directory.CreateDirectory(dir);
		KeepModWindows = true;
		foreach ((string name, Building b) in new[] { ("smelter", smelter), ("research_bench", bench), ("multi_analyzer", analyzer), ("vitals_monitor", monitor) })
		{
			Find.Selector.ClearSelection();
			Find.Selector.Select(b);
			foreach (object o in Shot(dir, name)) yield return o;
		}
		Find.Selector.ClearSelection();
		var window = new Dialog_ModSettings(LoadedModManager.GetMod<EnergySaverMod.Source.Core.Mod.EnergySaverMod>());
		Find.WindowStack.Add(window);
		foreach (object o in Shot(dir, "settings")) yield return o;
		Find.WindowStack.TryRemove(window, false);
		KeepModWindows = false;
		t.Info("screenshots in " + dir);
	}

	static IEnumerable<object> Shot(string dir, string name)
	{
		yield return Wait.DrawnFrames(40);
		ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
		yield return Wait.DrawnFrames(5);
	}

	// ------------------------------------------------------------------ a small colony, for the Steam preview image

	static Building colonySmithy, colonyStove, colonyBench;

	/// <summary>Spawns the def if this game has it (DLC buildings, stuff); null otherwise.</summary>
	static Thing Put(string defName, int x, int z, Rot4 rot, ThingDef stuff = null)
	{
		ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
		if (def == null) return null;
		Thing th = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff ?? GenStuff.DefaultStuffFor(def) : null);
		if (th.def.CanHaveFaction) th.SetFaction(Faction.OfPlayer);
		return GenSpawn.Spawn(th, C(x, z), CurMap, rot, WipeMode.Vanish);
	}

	/// <summary>Granite walls on the edge of the rect (inclusive) with a conduit under each, floor inside. No roof.</summary>
	static void Room(int x0, int z0, int x1, int z1, string floor)
	{
		TerrainDef f = DefDatabase<TerrainDef>.GetNamedSilentFail(floor);
		for (int x = x0; x <= x1; x++)
		for (int z = z0; z <= z1; z++)
		{
			if (x == x0 || x == x1 || z == z0 || z == z1)
			{
				Put("Wall", x, z, Rot4.North, ThingDefOf.BlocksGranite);
				Put("PowerConduit", x, z, Rot4.North);
			}
			else if (f != null) CurMap.terrainGrid.SetTerrain(C(x, z), f);
		}
	}

	static void Door(int x, int z)
	{
		foreach (Thing th in CurMap.thingGrid.ThingsListAt(C(x, z)).ToList())
			if (th.def == ThingDefOf.Wall) th.Destroy(DestroyMode.Vanish);
		Put("Door", x, z, Rot4.North, ThingDefOf.Steel);
	}

	/// <summary>Exactly this many on this cell (shelves), no spreading to neighbours.</summary>
	static void Stack(ThingDef def, int count, int x, int z)
	{
		if (def == null) return;
		Thing th = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
		th.stackCount = System.Math.Min(count, def.stackLimit);
		GenSpawn.Spawn(th, C(x, z), CurMap);
	}

	[EsTest("demo.colony", PassesWithoutMod = true, About = "Workshop, kitchen and lab on solar power; a smith, a cook and a researcher at work, the other benches idle. For the Steam preview image.")]
	static IEnumerable<object> Colony(TestContext t)
	{
		// Ground: soil with grass instead of the arena's concrete.
		foreach (IntVec3 c in Arena.Rect.ExpandedBy(1).ClipInsideMap(CurMap)) CurMap.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);

		Room(2, 15, 18, 28, "MetalTile");     // workshop
		Room(18, 15, 26, 28, "SterileTile");  // kitchen
		Room(26, 15, 34, 28, "SilverTile");   // lab
		Door(18, 21); Door(26, 21); Door(10, 15); Door(30, 15);

		// Power: solar panels and batteries outside the lab.
		Put("SolarGenerator", 36, 25, Rot4.North);
		Put("SolarGenerator", 36, 30, Rot4.North);
		foreach (int x in new[] { 35, 36, 37, 38 }) Put("Battery", x, 20, Rot4.North);
		foreach (Building b in CurMap.listerBuildings.allBuildingsColonist)
			b.GetComp<CompPowerBattery>()?.SetStoredEnergyPct(0.8f);

		// Workshop: three benches on the back wall, steel on shelves at the front.
		Put("ElectricSmelter", 5, 27, Rot4.North);
		colonySmithy = (Building)Put("ElectricSmithy", 9, 27, Rot4.North);
		Put("TableMachining", 13, 27, Rot4.North);
		Put("ToolCabinet", 16, 27, Rot4.North);
		Put("FabricationBench", 15, 19, Rot4.North);
		Put("Shelf", 4, 16, Rot4.North, ThingDefOf.Steel);
		Put("Shelf", 6, 16, Rot4.North, ThingDefOf.Steel);
		Stack(ThingDefOf.Steel, 75, 4, 16); Stack(ThingDefOf.Steel, 60, 5, 16);
		Stack(ThingDefOf.ComponentIndustrial, 24, 6, 16); Stack(ThingDefOf.Plasteel, 40, 7, 16);
		Put("StandingLamp", 17, 24, Rot4.North);
		Put("StandingLamp", 3, 22, Rot4.North);

		// Kitchen: stove on the back wall.
		colonyStove = (Building)Put("ElectricStove", 22, 27, Rot4.North);
		Put("Shelf", 20, 16, Rot4.North, ThingDefOf.Steel);
		Put("Shelf", 23, 16, Rot4.North, ThingDefOf.Steel);
		Stack(DefDatabase<ThingDef>.GetNamedSilentFail("RawPotatoes"), 60, 20, 16); Stack(DefDatabase<ThingDef>.GetNamedSilentFail("RawCorn"), 50, 21, 16);
		Stack(ThingDefOf.MealSimple, 9, 23, 16); Stack(ThingDefOf.MealSimple, 6, 24, 16);
		Put("StandingLamp", 25, 23, Rot4.North);

		// Lab: hi-tech bench with a multi-analyzer, a plant in the corner.
		colonyBench = (Building)Put("HiTechResearchBench", 30, 26, Rot4.North);
		Put("MultiAnalyzer", 32, 22, Rot4.North);
		Put("PlantPot", 33, 16, Rot4.North);
		Put("Bookcase", 29, 16, Rot4.North, ThingDefOf.WoodLog);
		Put("StandingLamp", 27, 17, Rot4.North);
		FlushPower();

		// Outside: grass, a few dandelions and trees.
		ThingDef grass = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Grass"), dandelion = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Dandelion"),
			oak = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_TreeOak");
		foreach (IntVec3 c in Arena.Rect)
		{
			if (c.GetTerrain(CurMap) != TerrainDefOf.Soil || c.GetEdifice(CurMap) != null || c.GetFirstThing<Pawn>(CurMap) != null) continue;
			if (CurMap.thingGrid.ThingsListAt(c).Any(th => th.def.category == ThingCategory.Building)) continue;
			float r = Rand.Value;
			ThingDef p = r < 0.40f ? grass : r < 0.46f ? dandelion : null;
			if (p != null && GenSpawn.Spawn(p, c, CurMap) is Plant pl) pl.Growth = Rand.Range(0.4f, 1f);
		}
		foreach (var (x, z) in new[] { (0, 31), (21, 32), (1, 9), (39, 13), (28, 33) })
			if (oak != null && C(x, z).InBounds(CurMap) && C(x, z).GetEdifice(CurMap) == null && GenSpawn.Spawn(oak, C(x, z), CurMap, WipeMode.Vanish) is Plant tree)
				tree.Growth = 1f;

		yield return Wait.Ticks(30);
		t.Require(colonySmithy != null && colonyStove != null && colonyBench != null, "test setup: a bench is missing");

		var smithing = (Bill_Production)AddBill(colonySmithy, "Make_MeleeWeapon_Knife", 7, 24);
		smithing.repeatCount = 30;
		var cooking = (Bill_Production)AddBill(colonyStove, "CookMealSimple", 20, 24);
		cooking.repeatCount = 30;
		StartProject(PlainProject(colonyBench));

		Worker(Smithing, 8, 22);
		Worker(Cooking, 22, 22);
		Worker(Research, 30, 22);
		yield return Wait.Until(() => Workers.All(w => WorkingAt(w, colonySmithy) || WorkingAt(w, colonyStove) || WorkingAt(w, colonyBench)),
			"all three colonists at their bench", 6000);

		Find.Selector.ClearSelection();
		Find.CameraDriver.SetRootPosAndSize(C(20, 19).ToVector3Shifted(), 15f); // the preview is the middle 960x540 of a 1280x720 shot
		t.Info("colony ready");
	}

	[EsTest("demo.preview", PassesWithoutMod = false, About = "The small colony with the three colonists at work: saves ESTests/shots/preview.png for the Steam preview image.")]
	static IEnumerable<object> Preview(TestContext t)
	{
		foreach (object o in Colony(t)) yield return o;
		HideMouseover = true;
		Messages.Clear();
		bool helper = Prefs.AdaptiveTrainingEnabled;
		Prefs.AdaptiveTrainingEnabled = false;

		// Midday: no long morning shadows, no dim light.
		int hour = GenLocalDate.HourOfDay(CurMap);
		Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (12 - hour + 24) % 24 * GenDate.TicksPerHour);

		// Wait for a moment where all three are at their bench and powered, and the idle benches are off.
		yield return Wait.Until(() =>
			Workers.All(w => w.CurJob?.targetA.Thing is Building b && w.Position == b.InteractionCell) &&
			Powered(colonySmithy) && Powered(colonyStove) && Powered(colonyBench),
			"everyone working with power", 6000);
		t.Expect(CurMap.listerBuildings.allBuildingsColonist.Where(b => b is Building_WorkTable && b != colonySmithy && b != colonyStove && Flick(b) != null)
			.All(b => !IsOn(b)), "idle benches are switched off");

		string dir = Path.Combine(TestRunner.OutputDir, "shots");
		Directory.CreateDirectory(dir);
		KeepModWindows = true; // also stops forcing ultrafast speed
		Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
		foreach (object o in Shot(dir, "preview")) yield return o;
		KeepModWindows = false;

		Prefs.AdaptiveTrainingEnabled = helper;
		HideMouseover = false;
		t.Info("screenshot in " + dir);
	}

	public static bool HideMouseover;

	[HarmonyLib.HarmonyPatch(typeof(TooltipHandler), nameof(TooltipHandler.DoTooltipGUI))]
	static class HideTooltipPatch
	{
		static bool Prefix() => !HideMouseover;
	}

	[HarmonyLib.HarmonyPatch(typeof(MouseoverReadout), nameof(MouseoverReadout.MouseoverReadoutOnGUI))]
	static class HideMouseoverPatch
	{
		static bool Prefix() => !HideMouseover;
	}

	/// <summary>"Need colonist beds" and the like reach into the middle 960x540 the preview is cut from.</summary>
	[HarmonyLib.HarmonyPatch(typeof(AlertsReadout), nameof(AlertsReadout.AlertsReadoutOnGUI))]
	static class HideAlertsPatch
	{
		static bool Prefix() => !HideMouseover;
	}
}
