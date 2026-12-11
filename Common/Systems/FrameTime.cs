using System.Diagnostics;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Common.Systems
{
	public class FrameTime : ModSystem
	{
		const float MaxStep = 0.1f;

		static readonly Stopwatch clock = new();
		static double last;

		public static float Real { get; private set; }

		public static float Game => Main.gamePaused || !Main.instance.IsActive ? 0f : Real;

		public static double Now => clock.Elapsed.TotalSeconds;

		public static double GameClock { get; private set; }

		public override void Load()
		{
			clock.Restart();
			last = 0;
			On_Main.DoDraw += Tick;
		}

		public override void Unload()
		{
			clock.Stop();
			Real = 0f;
		}

		static void Tick(On_Main.orig_DoDraw orig, Main self, Microsoft.Xna.Framework.GameTime gameTime)
		{
			double now = clock.Elapsed.TotalSeconds;
			Real = (float)System.Math.Min(now - last, MaxStep);
			last = now;
			GameClock += Game;
			orig(self, gameTime);
		}
	}
}
