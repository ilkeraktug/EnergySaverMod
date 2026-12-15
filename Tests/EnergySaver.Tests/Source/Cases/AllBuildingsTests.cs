using System;
using System.Collections.Generic;
using System.Linq;
using EnergySaverTests.Framework;
using HarmonyLib;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>
/// One test per building of every loaded DLC (and mod), generated from the game's defs: nothing is listed by hand,
/// and a building that cannot be set up is a failure, never a skip.
///
/// What is expected comes from the intended behaviour (CLAUDE.md), not from the mod's code:
///   managed  = work table / research bench / multi-analyzer that does not work without power
///   opt-in   = work table that also works without power: left alone unless the player turns management on
///   others   = completely vanilla
/// </summary>
public static class AllBuildingsTests
{
	public enum Kind { Managed, OptIn, Vanilla }

	public static Kind KindOf(ThingDef def)
	{
		bool table = typeof(Building_WorkTable).IsAssignableFrom(def.thingClass) || typeof(Building_ResearchBench).IsAssignableFrom(def.thingClass);
		if (def.GetCompProperties<CompProperties_Flickable>() == null || !(table || def.defName == "MultiAnalyzer")) return Kind.Vanilla;
		return def.building.unpoweredWorkTableWorkSpeedFactor > 0f ? Kind.OptIn : Kind.Managed;
	}

	static IEnumerable<ThingDef> Buildings => DefDatabase<ThingDef>.AllDefsListForReading
		.Where(d => d.category == ThingCategory.Building && d.building != null && !d.IsBlueprint && !d.IsFrame)
		.OrderBy(d => d.defName, StringComparer.Ordinal);

	public static List<ThingDef> Flickables => Buildings.Where(d => d.comps != null && d.GetCompProperties<CompProperties_Flickable>() != null).ToList();

	public static List<ThingDef> WorkTables => Buildings.Where(d => d.thingClass != null && typeof(Building_WorkTable).IsAssignableFrom(d.thingClass)).ToList();

	static string Source(ThingDef def) => def.modContentPack?.Name ?? "?";

	static Building BuildCentered(ThingDef def) => Build(def.defName, C(16, PowerRow + 5));

	static bool HasVanillaToggle(Thing thing)
	{
		string desc = ((CompProperties_Flickable)thing.TryGetComp<CompFlickable>().props).commandDescKey.Translate().ToString();
		return Commands(thing).Any(c => c.defaultDesc == desc);
	}

	// ---------------------------------------------------------------- every building with a power switch

	[EsTestCases]
	static IEnumerable<TestCase> EveryFlickable() => Flickables.Select(def => new TestCase
	{
		Name = $"all.switch.{def.defName}",
		About = $"{def.defName} ({Source(def)}), expected {KindOf(def)}: state after building and which buttons it shows.",
		PassesWithoutMod = KindOf(def) == Kind.Vanilla,
		Body = t => Switchable(t, def),
	});

	static IEnumerable<object> Switchable(TestContext t, ThingDef def)
	{
		Kind kind = KindOf(def);
		PowerSupply();
		Building building = BuildCentered(def);
		t.Require(building.Spawned, "test setup: not spawned");
		yield return Wait.Ticks(60);
		t.Require(building.Spawned, "test setup: the building disappeared after spawning");

		bool on = IsOn(building);
		if (kind == Kind.Managed) t.Expect(!on, "switched off after building");
		else t.Expect(on, "left switched on after building");

		Find.Selector.ClearSelection();
		bool mod = HasSwitchButton(building), forbid = HasForbidButton(building), vanilla = HasVanillaToggle(building);
		if (kind == Kind.Vanilla)
		{
			t.Expect(!mod && !forbid, "has energy saver buttons");
			t.Expect(vanilla, "the game's power button is gone");
		}
		else
		{
			t.Expect(mod, "no 'Allow Switch Power' button");
			t.Expect(forbid, "no 'Allow Use Building' button");
			t.Expect(vanilla == (kind == Kind.OptIn), kind == Kind.OptIn ? "the game's power button is gone" : "the game's power button is shown");

			// management off: never left without power and without a way to get it
			if (mod) ClickSwitchPower(t, building);
			if (kind == Kind.Managed)
			{
				t.Expect(HasVanillaToggle(building), "unmanaged, but no game power button");
				t.Expect(IsOn(building), "unmanaged but left switched off");
				if (mod) ClickSwitchPower(t, building);
				t.Expect(!IsOn(building), "managed again and idle, but not switched off");
			}
			else
			{
				t.Expect(!IsOn(building), "management turned on for an idle building, but not switched off");
			}
			if (forbid)
			{
				ClickForbid(t, building);
				t.Expect(!IsOn(building), "forbidden but switched on");
				ClickForbid(t, building);
			}
		}
		yield return Wait.Ticks(30);
	}

	[EsTest("all.save_load.switches_and_choices", PassesWithoutMod = true /* checks nothing changes over save/load, which also holds without the mod */, About = "Every building with a switch, saved and loaded: same switch state, same management, no errors.")]
	static IEnumerable<object> SaveLoadAll(TestContext t)
	{
		var defs = Flickables;
		const int perBatch = 12;
		for (int first = 0; first < defs.Count; first += perBatch)
		{
			Reset();
			PowerSupply();
			var placed = new List<(ThingDef def, IntVec3 pos)>();
			int x = 1, z = PowerRow + 3, rowHeight = 0;
			foreach (ThingDef def in defs.Skip(first).Take(perBatch))
			{
				if (x + def.size.x + 2 > 39) { x = 1; z += rowHeight + 2; rowHeight = 0; }
				Building b = Build(def.defName, C(x + def.size.x / 2, z + def.size.z / 2));
				placed.Add((def, b.Position));
				x += def.size.x + 2;
				rowHeight = Math.Max(rowHeight, def.size.z);
			}
			yield return Wait.Ticks(30);
			var before = new Dictionary<ThingDef, (bool on, bool managed)>();
			foreach ((ThingDef def, IntVec3 pos) in placed)
			{
				Building b = (Building)CurMap.thingGrid.ThingsListAt(pos).FirstOrDefault(th => th.def == def);
				if (b == null) { t.Fail($"test setup: {def.defName} not found after placing"); continue; }
				before[def] = (IsOn(b), Managed(b));
			}
			foreach (object o in PersistenceTests.SaveAndLoad(t, "estest_all_switches")) yield return o;
			yield return Wait.Ticks(30);
			foreach ((ThingDef def, IntVec3 pos) in placed)
			{
				if (!before.TryGetValue(def, out var was)) continue;
				Building b = (Building)CurMap.thingGrid.ThingsListAt(pos).FirstOrDefault(th => th.def == def);
				if (b == null) { t.Fail($"{def.defName}: gone after load"); continue; }
				t.Expect(IsOn(b) == was.on, $"{def.defName}: switch was {(was.on ? "on" : "off")}, after load {(IsOn(b) ? "on" : "off")}");
				t.Expect(Managed(b) == was.managed, $"{def.defName}: management changed by save/load");
			}
		}
		t.Info($"{defs.Count} buildings with a switch checked");
	}

	// ---------------------------------------------------------------- every work table, used by a real colonist

	[EsTestCases]
	static IEnumerable<TestCase> EveryWorkTable() => WorkTables.Select(def => new TestCase
	{
		Name = $"all.use.{def.defName}",
		About = $"{def.defName} ({Source(def)}): a colonist does a bill on it; power before, during and after; 'Allow Use Building'.",
		PassesWithoutMod = KindOf(def) != Kind.Managed,
		Body = t => Use(t, def),
	});

	static bool IsCorpseSlot(IngredientCount i) => i.filter.AllowedThingDefs.Any() && i.filter.AllowedThingDefs.All(d => d.IsCorpse);

	/// <summary>Recipes a work giver of this table can do, the quickest and simplest first.</summary>
	static List<(RecipeDef recipe, WorkGiverDef giver)> Recipes(ThingDef table)
	{
		var givers = DefDatabase<WorkGiverDef>.AllDefsListForReading
			.Where(g => g.fixedBillGiverDefs != null && g.fixedBillGiverDefs.Contains(table) && g.workType != null)
			.OrderBy(g => g.defName, StringComparer.Ordinal).ToList();
		float Work(RecipeDef r) => r.workAmount > 0 ? r.workAmount : r.ProducedThingDef?.GetStatValueAbstract(StatDefOf.WorkToMake, GenStuff.DefaultStuffFor(r.ProducedThingDef)) ?? 100000f;
		return (table.AllRecipes ?? new List<RecipeDef>())
			.Where(r => !r.mechResurrection)
			.OrderBy(r => r.ingredients.Any(IsCorpseSlot) ? 1 : 0)
			.ThenBy(r => r.gestationCycles)
			.ThenBy(r => r.ingredients.Count)
			.ThenBy(Work)
			.ThenBy(r => r.defName, StringComparer.Ordinal)
			.Select(r => (r, givers.FirstOrDefault(g => r.requiredGiverWorkType == null || r.requiredGiverWorkType == g.workType)))
			.Where(x => x.Item2 != null)
			.ToList();
	}

	/// <summary>An ingredient the bill itself accepts (its default filter rejects human meat, fresh apparel to burn...).</summary>
	static ThingDef AcceptedIngredient(Bill bill, IngredientCount slot)
	{
		return slot.filter.AllowedThingDefs
			.Where(d => !d.IsCorpse && d.category == ThingCategory.Item)
			.OrderBy(d => d == ThingDefOf.Steel ? 0 : d.defName == "RawRice" ? 1 : d.defName == "Cloth" ? 2 : 3)
			.ThenBy(d => d.defName, StringComparer.Ordinal)
			.FirstOrDefault(d => bill.IsFixedOrAllowedIngredient(ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null)));
	}

	static Bill AddAnyBill(TestContext t, Building table, List<(RecipeDef recipe, WorkGiverDef giver)> recipes, out WorkGiverDef giver)
	{
		foreach ((RecipeDef recipe, WorkGiverDef workGiver) in recipes)
		{
			Bill bill = recipe.MakeNewBill();
			var ingredients = recipe.ingredients.Select(slot => (slot, def: IsCorpseSlot(slot) ? null : AcceptedIngredient(bill, slot))).ToList();
			if (ingredients.Any(i => i.def == null && !IsCorpseSlot(i.slot))) continue;

			((IBillGiver)table).BillStack.AddBill(bill);
			t.Info($"recipe {recipe.defName}, work type {workGiver.workType.defName}, " +
			       $"ingredients {string.Join(", ", ingredients.Select(i => i.def?.defName ?? "corpse"))}");
			int x = 3, z = 6;
			foreach ((IngredientCount slot, ThingDef def) in ingredients)
			{
				if (def == null)
				{
					Corpse corpse = SpawnCorpse("Hare", C(x++, z));
					t.Require(corpse != null, "test setup: no corpse");
					continue;
				}
				int need = Math.Max(def.stackLimit, (int)Math.Ceiling(slot.GetBaseCount()));
				while (need > 0)
				{
					int n = Math.Min(need, def.stackLimit);
					Spawn(def, n, C(x, z));
					need -= n;
					if (++x > 30) { x = 3; z += 2; }
				}
			}
			giver = workGiver;
			return bill;
		}
		t.Require(false, "test setup: no recipe with obtainable ingredients and a work giver");
		giver = null;
		return null;
	}

	static readonly System.Reflection.FieldInfo formingTicks = AccessTools.Field(typeof(Bill_Autonomous), "formingTicks");

	static IEnumerable<object> Use(TestContext t, ThingDef def)
	{
		Kind kind = KindOf(def);
		var recipes = Recipes(def);
		t.Require(recipes.Count > 0, "test setup: no recipe with a work giver");
		PowerSupply();
		Building table = BuildCentered(def);
		DestroyWatch.Thing = table;
		table.GetComp<CompRefuelable>()?.Refuel(10000f);
		yield return Wait.Ticks(60);

		var bill = (Bill_Production)AddAnyBill(t, table, recipes, out WorkGiverDef giver);
		Pawn worker = Worker(giver.workType, tags: giver.workTags);
		Draft(worker);
		bool gestator = table is Building_WorkTableAutonomous;
		// gestators and mechanitor-only recipes (subcore encoder): without a mechlink it only passed when an earlier
		// gestator test had left its mechanitor behind
		if ((gestator || bill.recipe.mechanitorOnlyRecipe) && !MechanitorUtility.IsMechanitor(worker))
			worker.health.AddHediff(HediffDefOf.MechlinkImplant, worker.health.hediffSet.GetBrain());

		// "Allow Use Building" off: nobody uses it
		if (HasForbidButton(table))
		{
			ClickForbid(t, table);
			worker.drafter.Drafted = false;
			bool used = false;
			foreach (object o in Watch(worker, table, () => used = true, 300)) yield return o;
			t.Expect(!used, "used although 'Allow Use Building' is off");
			Draft(worker);
			ClickForbid(t, table);
			yield return Wait.Ticks(10);
		}
		else
		{
			t.Expect(kind == Kind.Vanilla, "no 'Allow Use Building' button");
		}

		worker.drafter.Drafted = false;
		yield return WaitWorking(worker, table);
		t.Require(WorkingAt(worker, table), "colonist never started the bill");
		int hauling = Find.TickManager.TicksGame;
		// a gestator is loaded over many hauling trips (about 3000 ticks at normal speed, more for a slow colonist)
		yield return WaitAtBench(worker, table, gestator ? 20000 : 5000);
		if (gestator) t.Info($"at the bench after {Find.TickManager.TicksGame - hauling} ticks, move speed {worker.GetStatValue(StatDefOf.MoveSpeed):F1}");
		yield return Wait.Ticks(5);
		if (Flick(table) != null && WorkingAt(worker, table))
		{
			t.Expect(IsOn(table), "switched on while used");
			yield return Wait.Until(() => Powered(table) || !WorkingAt(worker, table), "power while used", 600);
			if (WorkingAt(worker, table)) t.Expect(Powered(table), "powered while used");
			if (WorkingAt(worker, table)) ExpectNoPowerIcon(t, table, "while used");
		}

		if (gestator)
		{
			var autonomous = (Building_WorkTableAutonomous)table;
			int cycles = 0;
			int start = Find.TickManager.TicksGame;
			while (bill.repeatCount > 0 && Find.TickManager.TicksGame - start < 40000)
			{
				Bill_Autonomous active = autonomous.ActiveBill;
				if (active != null && active.State.ToString() == "Forming" && !WorkingAt(worker, table))
				{
					yield return Wait.Ticks(200);
					active = autonomous.ActiveBill;
					if (active != null && active.State.ToString() == "Forming")
					{
						cycles++;
						t.Expect(IsOn(table) && Powered(table), $"cycle {cycles}: powered while forming on its own (on={IsOn(table)}, powered={Powered(table)})");
						formingTicks.SetValue(active, 2f);
					}
				}
				yield return Wait.Ticks(30);
			}
			t.Expect(cycles > 0, "never formed on its own");
		}
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(worker, table), "the bill to be finished", 150000);
		if (bill.repeatCount > 0)
			t.Info($"worker dead={worker.Dead} downed={worker.Downed} spawned={worker.Spawned} age={worker.ageTracker.AgeBiologicalYears} " +
			       $"hediffs={string.Join(", ", worker.health.hediffSet.hediffs.Select(h => h.def.defName))}; table spawned={table.Spawned} hp={table.HitPoints} " +
			       $"forming done={bill.repeatCount == 0} {(table.Spawned ? PowerState(table) : "")}");
		t.Expect(bill.repeatCount == 0, "the bill was not finished");
		Draft(worker);
		yield return Wait.Ticks(90);
		if (Flick(table) != null)
		{
			if (kind == Kind.Managed) t.Expect(!IsOn(table), "switched off after use");
			else t.Expect(IsOn(table), "left on after use");
		}
	}

	// ---------------------------------------------------------------- every research bench and research project

	[EsTestCases]
	static IEnumerable<TestCase> EveryResearchBench() => Buildings.Where(d => d.thingClass != null && typeof(Building_ResearchBench).IsAssignableFrom(d.thingClass))
		.Select(def => new TestCase
		{
			Name = $"all.research.{def.defName}",
			About = $"{def.defName} ({Source(def)}): a colonist researches at it.",
			PassesWithoutMod = KindOf(def) != Kind.Managed,
			Body = t => ResearchAt(t, def),
		});

	static IEnumerable<object> ResearchAt(TestContext t, ThingDef def)
	{
		PowerSupply();
		Building bench = BuildCentered(def);
		yield return Wait.Ticks(60);
		StartProject(PlainProject(bench));
		Pawn worker = Worker(Scenario.Research);
		yield return WaitAtBench(worker, bench);
		yield return Wait.Ticks(30);
		t.Require(WorkingAt(worker, bench), "colonist does not research here");
		if (Flick(bench) != null) t.Expect(IsOn(bench) && Powered(bench), "powered while used");
		ExpectNoPowerIcon(t, bench, "while used");
		Draft(worker);
		yield return Wait.Ticks(30);
		if (Flick(bench) != null) t.Expect(!IsOn(bench), "switched off after use");
	}

	[EsTest("all.projects.availability_with_idle_buildings", About = "Every research project: with its buildings built but switched off (idle), it must be selectable and doable exactly when it would be with them powered; without the facility it needs, never.")]
	static IEnumerable<object> Projects(TestContext t)
	{
		var projects = DefDatabase<ResearchProjectDef>.AllDefsListForReading
			.Where(p => p.requiredResearchBuilding != null || !p.requiredResearchFacilities.NullOrEmpty())
			.OrderBy(p => p.defName, StringComparer.Ordinal).ToList();
		var benches = projects.Select(p => p.requiredResearchBuilding ?? Def("HiTechResearchBench")).Distinct().ToList();
		int checkedCount = 0;
		foreach (ThingDef benchDef in benches)
		{
			var group = projects.Where(p => (p.requiredResearchBuilding ?? Def("HiTechResearchBench")) == benchDef).ToList();
			Reset();
			PowerSupply();
			var bench = (Building_ResearchBench)Build(benchDef.defName, C(12, PowerRow + 4));
			yield return Wait.Ticks(60);
			// without any facility
			foreach (ResearchProjectDef p in group.Where(p => !p.requiredResearchFacilities.NullOrEmpty()))
				t.Expect(!p.CanBeResearchedAt(bench, false) && !p.CanBeResearchedAt(bench, true), $"{p.defName}: accepted without the facility it needs");

			var facilities = group.SelectMany(p => p.requiredResearchFacilities ?? new List<ThingDef>()).Distinct().ToList();
			int x = 18;
			foreach (ThingDef f in facilities) { Build(f.defName, C(x, PowerRow + 4)); x += 4; }
			yield return Wait.Ticks(60);
			foreach (ResearchProjectDef p in group)
			{
				t.Expect(p.CanBeResearchedAt(bench, false), $"{p.defName}: not doable at an idle {benchDef.defName} with its facilities");
				t.Expect(p.PlayerHasAnyAppropriateResearchBench, $"{p.defName}: the research tab says there is no suitable bench");
				checkedCount++;
			}
		}
		t.Info($"{checkedCount} projects with bench or facility requirements checked");
	}
}
