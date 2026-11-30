using System.Collections.Generic;
using System.IO;
using System.Linq;
using EnergySaverMod.Source.Core.Container;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>
/// A save written by the current save format (keys flickableContainer / switchPowerContainer / IsPowerOffContainer),
/// so that later changes to the format can prove they still read old saves.
/// "fixture." tests only run when asked for explicitly: Tests/run-tests.sh --make-fixtures
/// </summary>
public static class FixtureTests
{
	public const string Save = "estest_fixture_v1";
	static IntVec3 Forbidden => C(6, 22);
	static IntVec3 Unmanaged => C(12, 22);

	[EsTest("fixture.v1_save", About = "Written with the 2025-08 save format. Keep the file; it cannot be recreated once the format changes.")]
	static IEnumerable<object> Make(TestContext t)
	{
		PowerSupply();
		Building forbidden = Build("ElectricSmelter", Forbidden);
		Building unmanaged = Build("ElectricSmithy", Unmanaged);
		yield return Wait.Ticks(30);
		ClickForbid(t, forbidden);
		ClickSwitchPower(t, unmanaged);
		GameDataSaveLoader.SaveGame(Save);
		yield return Wait.Frames(5);
		t.Info($"saved '{Save}'");
	}

	[EsTest("persistence.v1_save_still_loads")]
	static IEnumerable<object> Load(TestContext t)
	{
		if (!File.Exists(GenFilePaths.FilePathForSavedGame(Save))) t.Skip("no fixture save for this game version");
		foreach (object o in PersistenceTests.SaveAndLoad(t, Save, loadOnly: true)) yield return o;
		yield return Wait.Ticks(5);
		Building smelter = CurMap.thingGrid.ThingsListAt(Forbidden).OfType<Building>().FirstOrDefault(b => b.def.defName == "ElectricSmelter");
		Building smithy = CurMap.thingGrid.ThingsListAt(Unmanaged).OfType<Building>().FirstOrDefault(b => b.def.defName == "ElectricSmithy");
		t.Require(smelter != null && smithy != null, "test setup: fixture buildings not found");
		t.Expect(!FlickableContainer.GetIsAllowed(smelter), "'Allow Use Building' off was lost");
		t.Expect(!Managed(smithy), "'Allow Switch Power' off was lost");
	}
}
