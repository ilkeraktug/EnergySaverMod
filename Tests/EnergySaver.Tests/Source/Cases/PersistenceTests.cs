using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using EnergySaverMod.Source.Core.Container;
using EnergySaverMod.Source.Core.Mod;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using Verse.AI;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Save / load.</summary>
public static class PersistenceTests
{
	/// <summary>The keys the mod writes on every flickable building.</summary>
	public static readonly string[] ModKeys = { "flickableContainer", "switchPowerContainer", "IsPowerOffContainer", "energySaverInitialized" };

	public static IEnumerable<object> SaveAndLoad(TestContext t, string file, bool loadOnly = false)
	{
		Game old = Current.Game;
		if (!loadOnly)
		{
			GameDataSaveLoader.SaveGame(file);
			yield return Wait.Frames(5);
		}
		GameDataSaveLoader.LoadGame(file);
		yield return Wait.NewGame(old);
		Bind();
		t.Info($"loaded '{file}'");
	}

	static Building At(IntVec3 cell) => cell.GetFirstBuilding(CurMap) is Building b && b.TryGetComp<CompFlickable>() != null
		? b
		: CurMap.thingGrid.ThingsListAt(cell).OfType<Building>().First(x => x.TryGetComp<CompFlickable>() != null);

	static readonly IntVec3 none = IntVec3.Invalid;

	[EsTest("persistence.idle_states_survive_load")]
	static IEnumerable<object> P1(TestContext t)
	{
		PowerSupply();
		IntVec3 smelter = Build("ElectricSmelter", C(6, 22)).Position;
		Building tailor = Build("ElectricTailoringBench", C(14, 22));
		SetSwitchLikePlayer(tailor, true);
		IntVec3 tailorPos = tailor.Position;
		yield return Wait.Ticks(30);
		foreach (object o in SaveAndLoad(t, "estest_idle")) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(At(smelter)), "idle smelter on after load");
		t.Expect(IsOn(At(tailorPos)), "tailoring bench that was on is off after load");
	}

	[EsTest("persistence.first_save_keeps_switch_state", PassesWithoutMod = true, About = "A table that was on when the game was first saved must be on after loading.")]
	static IEnumerable<object> P2(TestContext t)
	{
		EnerySaverModSettings.bShouldSpawnUnpowered = false;
		PowerSupply();
		Building table = BuildTable("smelter");
		IntVec3 pos = table.Position;
		yield return Wait.Ticks(30);
		t.Require(IsOn(table), "test setup: smelter not on");
		foreach (object o in SaveAndLoad(t, "estest_first_save")) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(IsOn(At(pos)), "smelter that was on is switched off after the first save + load");
	}

	[EsTest("persistence.saving_does_not_change_management", PassesWithoutMod = true, About = "An autosave must not change which tables the mod switches.")]
	static IEnumerable<object> P3(TestContext t)
	{
		Building table = BuildTable("tailoring");
		yield return Wait.Ticks(30);
		t.Require(!Managed(table), "test setup: tailoring bench already managed");
		GameDataSaveLoader.SaveGame("estest_management");
		yield return Wait.Frames(5);
		t.Expect(!Managed(table), "after saving, the tailoring bench is suddenly switched by the mod");
	}

	[EsTest("persistence.player_choices_survive_load")]
	static IEnumerable<object> P4(TestContext t)
	{
		PowerSupply();
		Building smelter = Build("ElectricSmelter", C(6, 22));
		Building tailor = Build("ElectricTailoringBench", C(14, 22));
		yield return Wait.Ticks(30);
		bool tailorManaged = Managed(tailor);
		ClickForbid(t, smelter);
		ClickSwitchPower(t, tailor);
		IntVec3 sp = smelter.Position, tp = tailor.Position;
		foreach (object o in SaveAndLoad(t, "estest_choices")) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(!FlickableContainer.GetIsAllowed(At(sp)), "'Allow Use Building' off was lost");
		t.Expect(FlickableContainer.StateOf(Flick(At(sp))).ForbidOverlay.HasValue, "no 'forbidden' mark on the building after load");
		t.Expect(Managed(At(tp)) == !tailorManaged, "'Allow Switch Power' choice was lost");
		t.Expect(!Usable(At(sp)), "forbidden smelter usable after load");
	}

	[EsTest("persistence.load_mid_job")]
	static IEnumerable<object> P5(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		AddBill(table, Job("smelter").recipe);
		IntVec3 pos = table.Position;
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, table);
		// a skilled colonist can finish the slag right after the load: keep the job running past it
		var driver = (JobDriver_DoBill)worker.jobs.curDriver;
		yield return Wait.Until(() => driver.workLeft > 0f, "the recipe work to start", 600);
		driver.workLeft = 100000f;
		foreach (object o in SaveAndLoad(t, "estest_midjob")) yield return o;
		yield return Wait.Ticks(20);
		Building again = At(pos);
		Pawn same = CurMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => WorkingAt(p, again));
		t.Require(same != null, "test setup: nobody is working after load");
		Workers.Add(same);
		t.Expect(IsOn(again), "smelter in use is off after load");
		Draft(same);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(again), "smelter not switched off after the loaded job stops");
	}

	[EsTest("persistence.load_setting_off_keeps_vanilla_state", PassesWithoutMod = true)]
	static IEnumerable<object> P6(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		SetSwitchLikePlayer(table, true);
		IntVec3 pos = table.Position;
		yield return Wait.Ticks(30);
		EnerySaverModSettings.bShouldLoadPowerStateAfterLoad = false;
		foreach (object o in SaveAndLoad(t, "estest_vanilla_state")) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(IsOn(At(pos)), "smelter switched on by the player is off after load");
	}

	[EsTest("persistence.other_flickables_untouched", PassesWithoutMod = true)]
	static IEnumerable<object> P7(TestContext t)
	{
		Building on = Build("StandingLamp", C(6, 24)), off = Build("StandingLamp", C(8, 24));
		SetSwitchLikePlayer(off, false);
		IntVec3 a = on.Position, b = off.Position;
		yield return Wait.Ticks(30);
		foreach (object o in SaveAndLoad(t, "estest_lamps")) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(IsOn(At(a)), "lamp that was on is off after load");
		t.Expect(!IsOn(At(b)), "lamp that was off is on after load");
	}

	[EsTest("persistence.reload_in_same_session", About = "Load a save without restarting the game (quickload, or loading another colony): the mod must control the loaded buildings, not the old ones.")]
	static IEnumerable<object> P10(TestContext t)
	{
		PowerSupply();
		Building table = BuildTable("smelter");
		var bill = (Bill_Production)AddBill(table, Job("smelter").recipe);
		IntVec3 pos = table.Position;
		yield return Wait.Ticks(30);
		Pawn first = Worker(Crafting);
		yield return WaitAtBench(first, table);
		Draft(first);
		yield return Wait.Ticks(30);
		foreach (object o in SaveAndLoad(t, "estest_same_session")) yield return o;
		yield return Wait.Ticks(30);
		Building again = At(pos);
		Pawn worker = Worker(Crafting);
		yield return WaitAtBench(worker, again);
		yield return Wait.Until(() => Powered(again) || !WorkingAt(worker, again), "power while used", 600);
		t.Info(PowerState(again));
		t.Expect(IsOn(again) && Powered(again), "loaded smelter not powered while used");
		ExpectNoPowerIcon(t, again, "while used after loading");
		Draft(worker);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(again), "loaded smelter not switched off after the job stops");
	}

	/// <summary>Strips everything the mod writes from a save, as if it was made before the mod was added.</summary>
	static int StripModData(string file)
	{
		string path = GenFilePaths.FilePathForSavedGame(file);
		XDocument doc = XDocument.Load(path);
		List<XElement> data = doc.Descendants().Where(e => ModKeys.Contains(e.Name.LocalName)).ToList();
		foreach (XElement e in data) e.Remove();
		doc.Save(path);
		return data.Count;
	}

	[EsTest("persistence.mod_added_to_existing_save", PassesWithoutMod = true /* done by the GameComponent, which removing Harmony patches does not remove */, About = "Adding the mod to a running colony: unused managed tables are switched off; the tailoring bench (not managed) stays on and unmanaged.")]
	static IEnumerable<object> P8(TestContext t)
	{
		EnerySaverModSettings.bShouldSpawnUnpowered = false;
		Building tailor = Build("ElectricTailoringBench", C(14, 22));
		Building smelter = Build("ElectricSmelter", C(6, 22));
		IntVec3 pos = tailor.Position, smelterPos = smelter.Position;
		yield return Wait.Ticks(30);
		const string file = "estest_without_mod_data";
		GameDataSaveLoader.SaveGame(file);
		yield return Wait.Frames(5);
		t.Info($"removed {StripModData(file)} mod nodes from the save");
		foreach (object o in SaveAndLoad(t, file, loadOnly: true)) yield return o;
		yield return Wait.Ticks(30);
		t.Expect(IsOn(At(pos)), "tailoring bench switched off by adding the mod");
		t.Expect(!Managed(At(pos)), "tailoring bench is switched by the mod after adding it");
		t.Expect(!IsOn(At(smelterPos)), "unused smelter left on after adding the mod");
	}

	[EsTest("persistence.no_references_to_previous_game", PassesWithoutMod = true /* static fields, not a Harmony patch */, About = "Static collections in the mod must not keep buildings of games that were left.")]
	static IEnumerable<object> P9(TestContext t)
	{
		BuildTable("smelter");
		yield return Wait.Ticks(5);
		foreach (object o in SaveAndLoad(t, "estest_stale")) yield return o;
		var held = new List<string>();
		foreach (System.Type type in typeof(EnergySaverMod.Source.Core.Mod.EnergySaverMod).Assembly.GetTypes())
			foreach (System.Reflection.FieldInfo field in type.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
			{
				if (field.FieldType.ContainsGenericParameters || type.ContainsGenericParameters) continue;
				// weak tables keep nothing alive (their entries die with the object), so they are not "holding" it
				if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>)) continue;
				if (field.GetValue(null) is not System.Collections.IEnumerable items || items is string) continue;
				foreach (object item in items)
				{
					object key = item is System.Collections.DictionaryEntry e ? e.Key : item?.GetType().GetProperty("Key")?.GetValue(item) ?? item;
					Thing thing = key as Thing ?? (key as ThingComp)?.parent;
					if (thing != null && (thing.Destroyed || thing.Map == null || !Find.Maps.Contains(thing.Map))) held.Add($"{type.Name}.{field.Name}");
				}
			}
		t.Expect(held.Count == 0, $"{held.Count} references to buildings that no longer exist, in {string.Join(", ", held.Distinct())}");
	}
}
