using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using EnergySaverTests.Framework;
using RimWorld;
using Verse;
using static EnergySaverTests.Cases.Scenario;
using static EnergySaverTests.Framework.Arena;

namespace EnergySaverTests.Cases;

/// <summary>Biotech: machines that keep working after the colonist's job ends, and mechs as workers.</summary>
public static class MechTests
{
	[EsTest("mech.gestator_powered_while_gestating", PassesWithoutMod = true, About = "The colonist only loads the gestator; it then gestates on its own and needs power for that.")]
	static IEnumerable<object> M1(TestContext t)
	{
		if (!ModsConfig.BiotechActive) t.Skip("Biotech not active");
		PowerSupply();
		var gestator = (Building_MechGestator)Build("MechGestator", C(10, PowerRow + 4));
		yield return Wait.Ticks(30);
		Pawn worker = Worker(Smithing);
		worker.health.AddHediff(HediffDefOf.MechlinkImplant, worker.health.hediffSet.GetBrain());
		t.Require(MechanitorUtility.IsMechanitor(worker), "test setup: not a mechanitor");
		AddBill(gestator, "Militor");
		yield return Wait.Until(() => gestator.ActiveMechBill != null && gestator.ActiveMechBill.State.ToString() == "Forming" || (gestator.ActiveMechBill != null && !WorkingAt(worker, gestator) && gestator.ActiveMechBill.State.ToString() != "Gathering"),
			"the gestator to be loaded", 30000);
		t.Require(gestator.ActiveMechBill != null, "test setup: gestation never started");
		Draft(worker);
		yield return Wait.Ticks(300);
		t.Info($"gestator state={gestator.ActiveMechBill?.State} on={IsOn(gestator)} powered={Powered(gestator)}");
		t.Expect(IsOn(gestator), "gestator switched off while it is gestating");
		t.Expect(Powered(gestator), "gestator unpowered while it is gestating");
	}

	static readonly System.Reflection.FieldInfo overlayPowerOff = AccessTools.Field(typeof(CompPowerTrader), "overlayPowerOff");

	/// <summary>A player fabricor whose only work is <paramref name="work"/>, overseen by a drafted mechanitor.</summary>
	static Pawn MechWorker(TestContext t, WorkTypeDef work)
	{
		Pawn boss = Worker(Smithing, 2, 2);
		Draft(boss);
		Teleport(boss, C(2, 2));
		if (!MechanitorUtility.IsMechanitor(boss)) boss.health.AddHediff(HediffDefOf.MechlinkImplant, boss.health.hediffSet.GetBrain());
		t.Require(MechanitorUtility.IsMechanitor(boss), "test setup: not a mechanitor");

		Pawn mech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("Mech_Fabricor"), Faction.OfPlayer, forceGenerateNewPawn: true));
		GenSpawn.Spawn(mech, C(4, 2), CurMap);
		boss.relations.AddDirectRelation(PawnRelationDefOf.Overseer, mech);
		t.Require(mech.GetOverseer() == boss, "test setup: mech has no overseer");
		t.Require(mech.workSettings != null && !mech.WorkTypeIsDisabled(work), $"test setup: fabricor cannot do {work.defName}");
		mech.workSettings.EnableAndInitialize();
		foreach (WorkTypeDef w in DefDatabase<WorkTypeDef>.AllDefsListForReading)
			if (!mech.WorkTypeIsDisabled(w)) mech.workSettings.SetPriority(w, w == work ? 1 : 0);
		return mech;
	}

	[EsTest("mech.mech_worker_powers_table", About = "Steam report: mechs did not switch power. A fabricor doing a bill must get the switched-off smithy powered, without the power-off icon, and leave it off afterwards.")]
	static IEnumerable<object> M2(TestContext t)
	{
		if (!ModsConfig.BiotechActive) t.Skip("Biotech not active");
		PowerSupply();
		Building table = BuildTable("smithy");
		var bill = (Bill_Production)AddBill(table, Job("smithy").recipe);
		yield return Wait.Ticks(30);
		t.Require(!IsOn(table), "test setup: smithy not switched off while idle");
		Pawn mech = MechWorker(t, Smithing);
		yield return Wait.Until(() => WorkingAt(mech, table) && mech.Position == table.InteractionCell && !mech.pather.Moving,
			"the fabricor to stand working at the smithy", 5000);
		yield return Wait.Ticks(10);
		t.Require(WorkingAt(mech, table), "test setup: the job ended before it could be checked");
		t.Expect(IsOn(table), "smithy switched on while a mech works at it");
		t.Expect(Powered(table), "smithy powered while a mech works at it");
		t.Expect(overlayPowerOff.GetValue(table.GetComp<CompPowerTrader>()) == null, "power-off icon shown while a mech works at the smithy");
		yield return Wait.Until(() => bill.repeatCount == 0 && !WorkingAt(mech, table), "the bill to be finished", 30000);
		yield return Wait.Ticks(30);
		t.Expect(!IsOn(table), "smithy switched off after the mech finished the bill");
	}
}
