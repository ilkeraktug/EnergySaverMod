using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EnergySaverMod.Source.Core.Mod;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace EnergySaverTests.Framework;

/// <summary>
/// A cleared, flat square in the middle of the quicktest map. Every test starts with Reset():
/// everything inside is wiped, colonists are parked, research and game conditions are cleared and mod
/// settings go back to defaults. Coordinates passed to the builders are relative to the arena's lower-left corner.
/// </summary>
public static class Arena
{
	public const int Size = 40;
	/// <summary>Row the power conduit is built on; buildings at z = PowerRow+2 .. PowerRow+5 connect to it.</summary>
	public const int PowerRow = 18;

	public static Map CurMap;
	public static CellRect Rect;
	public static readonly List<Pawn> Workers = new();
	/// <summary>Keep batteries full (tests that need an empty net switch this off).</summary>
	public static bool KeepBatteriesFull = true;
	private static Dictionary<FieldInfo, object> defaultModSettings;

	public static IntVec3 C(int x, int z) => new IntVec3(Rect.minX + x, 0, Rect.minZ + z);
	public static CellRect R(int x, int z, int w, int h) => new CellRect(Rect.minX + x, Rect.minZ + z, w, h);

	// ------------------------------------------------------------------ lifecycle

	public static void GlobalSetup()
	{
		DebugSettings.enableRandomMentalStates = false;
		DebugSettings.enableStoryteller = false;

		defaultModSettings = typeof(EnerySaverModSettings)
			.GetFields(BindingFlags.Public | BindingFlags.Static)
			.Where(f => !f.IsLiteral && !f.IsInitOnly)
			.ToDictionary(f => f, f => f.GetValue(null));

		Bind();
		TestRunner.Write($"Map {CurMap.Size.x}x{CurMap.Size.z}, arena {Rect}");

		// Remove everything that could interfere: animals, visitors, stockpiles.
		foreach (Pawn p in CurMap.mapPawns.AllPawnsSpawned.ToList())
			if (p.Faction != Faction.OfPlayer) p.Destroy(DestroyMode.Vanish);
		foreach (Zone z in CurMap.zoneManager.AllZones.ToList())
			if (z is Zone_Stockpile) z.Delete();
	}

	/// <summary>Re-acquire the map after a save was loaded.</summary>
	public static void Bind()
	{
		CurMap = Find.CurrentMap;
		int size = Math.Min(Size, Math.Min(CurMap.Size.x, CurMap.Size.z) - 12);
		Rect = CellRect.CenteredOn(CurMap.Center, size / 2).ClipInsideMap(CurMap);
		Workers.Clear();
	}

	static readonly System.Reflection.MethodInfo foundationAt = HarmonyLib.AccessTools.Method(typeof(TerrainGrid), "FoundationAt", new[] { typeof(IntVec3) });
	static readonly System.Reflection.MethodInfo removeFoundation = HarmonyLib.AccessTools.Method(typeof(TerrainGrid), "RemoveFoundation");

	public static void Reset()
	{
		if (CurMap != Find.CurrentMap) Bind();
		DestroyWatch.Thing = null; // the reset itself clears the arena
		DestroyWatch.Damaged = false;

		foreach (var kv in defaultModSettings) kv.Key.SetValue(null, kv.Value);
		KeepModWindows = false;
		KeepBatteriesFull = true;
		OnGui = null;
		Find.Selector.ClearSelection();
		StopResearch();
		foreach (GameCondition c in CurMap.gameConditionManager.ActiveConditions.ToList()) c.End();
		// no rain: an unroofed battery short-circuits in it and sets the arena on fire (weather changes are patched off)
		CurMap.weatherManager.curWeather = WeatherDefOf.Clear;
		CurMap.weatherManager.lastWeather = WeatherDefOf.Clear;

		foreach (Pawn p in CurMap.mapPawns.FreeColonistsSpawned.ToList())
		{
			if (p.Downed) { p.Destroy(DestroyMode.Vanish); continue; }
			p.jobs?.StopAll();
			p.carryTracker?.DestroyCarriedThing();
			p.inventory?.innerContainer.ClearAndDestroyContents();
		}

		foreach (Zone z in CurMap.zoneManager.AllZones.ToList())
			if (z.Cells.Any(c => Rect.ExpandedBy(1).Contains(c))) z.Delete();

		foreach (IntVec3 c in Rect.ExpandedBy(1).ClipInsideMap(CurMap))
		{
			foreach (Thing t in CurMap.thingGrid.ThingsListAt(c).ToList())
			{
				if (t is Pawn p && p.Faction == Faction.OfPlayer) continue;
				if (!t.Destroyed && t.def.destroyable) t.Destroy(DestroyMode.Vanish);
			}
			// gravship substructure (Odyssey) is a foundation layer under the terrain
			if (foundationAt?.Invoke(CurMap.terrainGrid, new object[] { c }) != null) removeFoundation.Invoke(CurMap.terrainGrid, new object[] { c, false });
			CurMap.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
			CurMap.roofGrid.SetRoof(c, null);
			CurMap.fogGrid.Unfog(c);
		}

		// Anything haulable elsewhere on the map must not steal our workers' attention.
		foreach (Thing t in CurMap.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).ToList())
			if (t.Spawned && !Rect.Contains(t.Position)) t.SetForbidden(true, false);
		// Benches left outside the arena (crash-landed starting gear) must not be worked at either.
		foreach (Building b in CurMap.listerBuildings.allBuildingsColonist.ToList())
			if (!Rect.Contains(b.Position) && (b is Building_WorkTable || b is Building_ResearchBench)) b.Destroy(DestroyMode.Vanish);

		foreach (Pawn p in CurMap.mapPawns.AllPawnsSpawned.ToList())
			if ((p.Faction != Faction.OfPlayer || !p.RaceProps.Humanlike) && !p.Dead) p.Destroy(DestroyMode.Vanish);

		// Apply the removals now: rebuilding a conduit on the same cell in the same tick left some buildings unconnected.
		FlushPower();

		Park();
	}

	public static void FlushPower() => CurMap.powerNetManager.UpdatePowerNetsAndConnections_First();

	public static void StopResearch()
	{
		ResearchProjectDef current = Find.ResearchManager.GetProject();
		if (current != null) Find.ResearchManager.StopProject(current);
	}

	/// <summary>Every colonist drafted and moved out of the arena.</summary>
	public static void Park()
	{
		foreach (Pawn p in CurMap.mapPawns.FreeColonistsSpawned.ToList())
		{
			p.jobs?.StopAll();
			if (p.drafter != null) p.drafter.Drafted = true;
			Teleport(p, ParkingCell());
		}
		Workers.Clear();
	}

	/// <summary>
	/// One skilled colonist whose only job is <paramref name="work"/>. Call again to get a second worker
	/// (a colonist already working is not reused). <paramref name="tags"/>: work tags the work giver needs on top
	/// of its work type (drug synthesis is Crafting, but also needs Intellectual).
	/// </summary>
	public static Pawn Worker(WorkTypeDef work, int x = 2, int z = 2, WorkTags tags = WorkTags.None)
	{
		Pawn pawn = CurMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => !Workers.Contains(p) && Capable(p, work, tags));
		for (int tries = 0; pawn == null && tries < 60; tries++)
		{
			Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true));
			GenSpawn.Spawn(p, C(x, z), CurMap);
			if (Capable(p, work, tags)) pawn = p;
			else p.Destroy(DestroyMode.Vanish);
		}
		if (pawn == null) throw new SkipException($"no colonist can do {work.defName}");

		foreach (SkillRecord skill in pawn.skills.skills)
			if (!skill.TotallyDisabled) skill.Level = 20;
		pawn.workSettings.EnableAndInitialize();
		foreach (WorkTypeDef w in DefDatabase<WorkTypeDef>.AllDefsListForReading)
			if (!pawn.WorkTypeIsDisabled(w)) pawn.workSettings.SetPriority(w, w == work ? 1 : 0);
		// Needs are kept full, so in its sleep hours a colonist would wander instead of working. Work all day.
		if (pawn.timetable != null)
			for (int hour = 0; hour < 24; hour++)
				pawn.timetable.SetAssignment(hour, TimeAssignmentDefOf.Anything);
		Teleport(pawn, C(x, z));
		pawn.drafter.Drafted = false;
		Workers.Add(pawn);
		return pawn;
	}

	private static bool Capable(Pawn p, WorkTypeDef work, WorkTags tags) =>
		!p.DevelopmentalStage.Baby() && !p.Downed && p.skills != null && p.workSettings != null && p.drafter != null &&
		!p.WorkTypeIsDisabled(work) && !p.WorkTypeIsDisabled(WorkTypeDefOf.Hauling) && !p.WorkTagIsDisabled(tags);

	private static IntVec3 ParkingCell()
	{
		CellRect keepOut = Rect.ExpandedBy(3);
		foreach (IntVec3 c in GenRadial.RadialCellsAround(Rect.CenterCell, Rect.Width, Math.Min(55f, GenRadial.MaxRadialPatternRadius - 1f)))
			if (c.InBounds(CurMap) && !keepOut.Contains(c) && c.Standable(CurMap)) return c;
		return Rect.Min;
	}

	public static void Teleport(Pawn p, IntVec3 c)
	{
		p.Position = c;
		p.Notify_Teleported();
	}

	// ------------------------------------------------------------------ keep the sim running

	/// <summary>UI tests: keep dialogs open so the game draws them (normally pausing windows are closed).</summary>
	public static bool KeepModWindows;

	/// <summary>UI tests: code to run in the game's GUI pass every frame.</summary>
	public static System.Action OnGui;

	public static void KeepGameRunning()
	{
		if (Find.TickManager == null || KeepModWindows) return;
		foreach (Window w in Find.WindowStack.Windows.ToList())
			if (w.forcePause || w is Dialog_MessageBox || w is Dialog_NodeTree)
				Find.WindowStack.TryRemove(w, false);
		if (Find.TickManager.CurTimeSpeed != TimeSpeed.Ultrafast)
			Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
	}

	public static void KeepPawnsHappy()
	{
		// After a save is loaded the arena still points at the old map until the test re-binds; use the live one.
		Map map = Find.CurrentMap;
		if (map == null || Find.TickManager.TicksGame % 60 != 0) return;
		foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
		{
			if (p.needs == null) continue;
			foreach (Need n in p.needs.AllNeeds)
			{
				if (n is Need_Mood) continue;
				try { n.CurLevelPercentage = 1f; } catch { }
			}
		}
		if (KeepBatteriesFull)
			foreach (Building b in map.listerBuildings.allBuildingsColonist)
				b.GetComp<CompPowerBattery>()?.SetStoredEnergyPct(1f);
		// An idle colonist only looks for work again when its wander ends; cut long wanders short.
		foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
		{
			if (!Workers.Contains(p)) continue;
			Job job = p.CurJob;
			if (job == null || (job.def != JobDefOf.GotoWander && job.def != JobDefOf.Wait_Wander)) continue;
			if (Find.TickManager.TicksGame - job.startTick > 120) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
		}
	}

	// ------------------------------------------------------------------ builders

	public static ThingDef Def(string defName) =>
		DefDatabase<ThingDef>.GetNamedSilentFail(defName) ?? throw new SkipException($"ThingDef '{defName}' not found");

	/// <summary>Builds like a finished construction: spawned fresh (not "after load"), owned by the player.</summary>
	public static Building Build(string defName, IntVec3 cell, Faction faction = null)
	{
		ThingDef def = Def(defName);
		Thing t = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
		t.SetFaction(faction ?? Faction.OfPlayer);
		// wall lamps and the like need the wall they hang on (one cell in the direction they face)
		if (def.building.isAttachment && (cell + IntVec3.North).GetFirstBuilding(CurMap) == null) Build("Wall", cell + IntVec3.North);
		var building = (Building)GenSpawn.Spawn(t, cell, CurMap, Rot4.North);
		FlushPower();
		return building;
	}

	/// <summary>A conduit row and one full battery. Yield Wait.Ticks(30) afterwards so the power net forms.</summary>
	public static Building PowerSupply()
	{
		for (int x = 2; x <= 37; x++) Build("PowerConduit", C(x, PowerRow));
		Build("PowerConduit", C(19, PowerRow - 1));
		Building battery = Build("Battery", C(19, PowerRow - 3));
		battery.GetComp<CompPowerBattery>().SetStoredEnergyPct(1f);
		return battery;
	}

	public static Thing Spawn(ThingDef def, int count, IntVec3 cell, ThingDef stuff = null)
	{
		Thing t = ThingMaker.MakeThing(def, stuff ?? (def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null));
		t.stackCount = Math.Min(count, def.stackLimit);
		GenPlace.TryPlaceThing(t, cell, CurMap, ThingPlaceMode.Near, out Thing placed);
		placed?.SetForbidden(false, false);
		return placed;
	}

	public static RecipeDef Recipe(string defName) =>
		DefDatabase<RecipeDef>.GetNamedSilentFail(defName) ?? throw new SkipException($"RecipeDef '{defName}' not found");

	/// <summary>Adds a bill and lays out enough of every ingredient for it.</summary>
	public static Bill AddBill(Building table, string recipeName, int x = 4, int z = 6)
	{
		RecipeDef recipe = Recipe(recipeName);
		Bill bill = recipe.MakeNewBill();
		((IBillGiver)table).BillStack.AddBill(bill);
		int i = 0;
		foreach (IngredientCount ingredient in recipe.ingredients)
		{
			ThingDef def = PickIngredient(recipe, ingredient);
			if (def == null) throw new SkipException($"no ingredient for {recipeName}");
			// generous: recipes count by volume or nutrition, so one stack per ingredient slot (or more if asked for)
			int need = Math.Max(def.stackLimit, (int)Math.Ceiling(ingredient.GetBaseCount()));
			while (need > 0)
			{
				int n = Math.Min(need, def.stackLimit);
				Spawn(def, n, C(x + i++, z));
				need -= n;
			}
		}
		return bill;
	}

	public static ThingDef PickIngredient(RecipeDef recipe, IngredientCount slot)
	{
		// recipes whose fixed filter is empty (mech recipes) still list their ingredients on the slot
		var allowed = slot.filter.AllowedThingDefs.ToList();
		var fixedToo = allowed.Where(d => recipe.fixedIngredientFilter == null || recipe.fixedIngredientFilter.Allows(d)).ToList();
		return (fixedToo.Count > 0 ? fixedToo : allowed)
			.Where(d => !d.IsCorpse)
			.OrderBy(d => d == ThingDefOf.Steel ? 0 : d.defName == "RawRice" ? 1 : d.defName == "Cloth" ? 2 : 3)
			.ThenBy(d => d.defName, StringComparer.Ordinal).FirstOrDefault();
	}

	public static Corpse SpawnCorpse(string pawnKind, IntVec3 cell)
	{
		Pawn p = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(pawnKind), null);
		GenSpawn.Spawn(p, cell, CurMap);
		p.Kill(null);
		p.Corpse?.SetForbidden(false, false);
		return p.Corpse;
	}

	// ------------------------------------------------------------------ state

	public static CompFlickable Flick(Thing t) => t.TryGetComp<CompFlickable>();
	public static bool IsOn(Thing t) => Flick(t).SwitchIsOn;
	public static bool Powered(Thing t) => t.TryGetComp<CompPowerTrader>()?.PowerOn ?? false;

	/// <summary>Switch like a finished vanilla flick job: what the player does, bypassing the mod.</summary>
	public static void SetSwitchLikePlayer(Thing t, bool on)
	{
		CompFlickable f = Flick(t);
		AccessTools.Field(typeof(CompFlickable), "wantSwitchOn").SetValue(f, on);
		f.SwitchIsOn = on;
	}

	public static bool WorkingAt(Pawn p, Thing building) =>
		p.CurJob != null &&
		(((p.CurJobDef == JobDefOf.DoBill || p.CurJobDef == JobDefOf.Research) && p.CurJob.targetA.Thing == building) ||
		 (p.CurJobDef == JobDefOf.AnalyzeItem && p.CurJob.targetB.Thing == building));
}
