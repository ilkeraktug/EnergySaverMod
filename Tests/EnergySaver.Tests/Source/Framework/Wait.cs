using System;
using System.Linq;
using RimWorld;
using Verse;

namespace EnergySaverTests.Framework;

/// <summary>Things a test coroutine can yield.</summary>
public abstract class Wait
{
	public bool TimedOut { get; protected set; }
	public int TimeoutTicks { get; protected set; } = -1;
	public virtual string Describe => GetType().Name;
	public virtual void Begin() { }
	public abstract bool IsDone(TestContext t);

	public static Wait Frames(int n) => new FrameWait(n);
	public static Wait Ticks(int n) => new TickWait(n);
	public static Wait Until(Func<bool> condition, string what, int timeoutTicks = 15000) => new UntilWait(condition, what, timeoutTicks);

	/// <summary>Wait for a different Game instance (after LoadGame) to be fully playing.</summary>
	public static Wait NewGame(Game old) => new NewGameWait(old);

	/// <summary>Waits that must be polled per rendered frame because no game ticks happen meanwhile (loading).</summary>
	public abstract class UpdateOnly : Wait { }

	/// <summary>Wait for <paramref name="n"/> rendered frames (UI tests: the game must actually draw).</summary>
	public static Wait DrawnFrames(int n) => new DrawnFrameWait(n);

	private class DrawnFrameWait : UpdateOnly
	{
		private int left;
		public DrawnFrameWait(int n) { left = n; }
		public override string Describe => $"{left} drawn frames";
		public override bool IsDone(TestContext t) => --left <= 0;
	}

	private static int Now => Find.TickManager?.TicksGame ?? 0;

	private class FrameWait : Wait
	{
		private int left;
		public FrameWait(int n) { left = n; }
		public override bool IsDone(TestContext t) => --left <= 0;
	}

	private class TickWait : Wait
	{
		private readonly int n;
		private int until;
		public TickWait(int n) { this.n = n; }
		public override string Describe => $"{n} ticks";
		public override void Begin() { until = Now + n; }
		public override bool IsDone(TestContext t) => Now >= until;
	}

	private class UntilWait : Wait
	{
		private readonly Func<bool> cond;
		private readonly string what;
		private int deadline;
		public UntilWait(Func<bool> c, string w, int timeout) { cond = c; what = w; TimeoutTicks = timeout; }
		public override string Describe => what;
		public override void Begin() { deadline = Now + TimeoutTicks; }
		public override bool IsDone(TestContext t)
		{
			if (cond()) return true;
			if (Now >= deadline) { TimedOut = true; return true; }
			return false;
		}
	}

	private class NewGameWait : UpdateOnly
	{
		private readonly Game old;
		private int stableFrames;
		public NewGameWait(Game g) { old = g; }
		public override string Describe => "save to finish loading";
		public override bool IsDone(TestContext t)
		{
			if (Verse.Current.Game == null || Verse.Current.Game == old || Verse.Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || LongEventHandler.AnyEventNowOrWaiting)
			{
				stableFrames = 0;
				return false;
			}
			return ++stableFrames > 10;
		}
	}
}
