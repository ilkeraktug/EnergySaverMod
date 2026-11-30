using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using EnergySaverTests.Framework;
using RimWorld;
using UnityEngine;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

public static class UiAndPerfTests
{
	static EnergySaverMod.Source.Core.Mod.EnergySaverMod TheMod => LoadedModManager.GetMod<EnergySaverMod.Source.Core.Mod.EnergySaverMod>();

	[EsTest("ui.buttons_draw", PassesWithoutMod = true, About = "Selecting buildings draws their buttons without errors.")]
	static IEnumerable<object> U1(TestContext t)
	{
		var built = new[] { BuildTable("smelter"), ResearchBench(18), Build("VitalsMonitor", C(24, 22)) };
		yield return Wait.Ticks(5);
		foreach (Building b in built)
		{
			Find.Selector.ClearSelection();
			Find.Selector.Select(b);
			yield return Wait.DrawnFrames(20);
		}
		Find.Selector.ClearSelection();
	}

	[EsTest("ui.settings_window_draws", PassesWithoutMod = true)]
	static IEnumerable<object> U2(TestContext t)
	{
		KeepModWindows = true;
		var window = new Dialog_ModSettings(TheMod);
		Find.WindowStack.Add(window);
		yield return Wait.DrawnFrames(40);
		t.Expect(Find.WindowStack.IsOpen(window), "settings window closed by itself");
		Find.WindowStack.TryRemove(window, false);
		KeepModWindows = false;
	}

	[EsTest("ui.translations_have_the_same_keys", PassesWithoutMod = true)]
	static IEnumerable<object> U3(TestContext t)
	{
		HashSet<string> Keys(string language) => new HashSet<string>(XDocument
			.Load(Path.Combine(TheMod.Content.RootDir, "Languages", language, "Keyed", "strings.xml"))
			.Root.Elements().Select(e => e.Name.LocalName));
		HashSet<string> english = Keys("English"), turkish = Keys("Turkish");
		t.Expect(english.SetEquals(turkish), "keys differ: " + string.Join(", ", english.Except(turkish).Concat(turkish.Except(english))));
		yield break;
	}

	[EsTest("perf.many_tables_tick_time", PassesWithoutMod = true, About = "Informational: simulation time per tick with 18 tables being worked (compare with a --control run).")]
	static IEnumerable<object> Perf(TestContext t)
	{
		PowerSupply();
		for (int x = 0; x < 6; x++)
		{
			Building table = Build("ElectricSmithy", C(5 + x * 5, PowerRow + 3));
			var bill = (Bill_Production)AddBill(table, "Make_MeleeWeapon_Knife", 3 + x * 5, 8);
			bill.repeatCount = 50;
		}
		for (int i = 0; i < 6; i++) Worker(Smithing, 2 + i, 2);
		yield return Wait.Ticks(300);
		var watch = Stopwatch.StartNew();
		const int ticks = 3000;
		yield return Wait.Ticks(ticks);
		t.Info($"{watch.Elapsed.TotalMilliseconds / ticks:F3} ms/tick over {ticks} ticks");
	}
}
