using JuicyMod.Common.Configs;
using JuicyMod.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class WaterSplash : ModPlayer
	{
		const float MinSpeed = 2f;

		static readonly Color Water = new(120, 170, 235);
		static readonly Color Lava = new(255, 120, 40);
		static readonly Color Honey = new(250, 190, 60);
		static readonly Color Shimmer = new(220, 170, 255);

		bool wasWet;
		float lastFall;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.WaterSplash ?? true);

		public override void PostUpdate()
		{
			if (Main.dedServ)
				return;
			bool wet = Player.wet;
			if (Enabled && wet && !wasWet && lastFall >= MinSpeed && !Player.dead)
			{
				var color = Player.lavaWet ? Lava : Player.honeyWet ? Honey : Player.shimmerWet ? Shimmer : Water;
				int count = (int)((10 + lastFall * 3f) * JuicyConfig.Strength);
				Blood.Splash(new Vector2(Player.Center.X, Player.position.Y + Player.height * 0.6f), Player.width + 8, color, System.Math.Min(count, 50), 2.5f + lastFall * 0.45f);
			}
			wasWet = wet;
			lastFall = Player.velocity.Y;
		}
	}
}
