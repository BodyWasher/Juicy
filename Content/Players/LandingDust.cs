using JuicyMod.Common.Configs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class LandingDust : ModPlayer
	{
		const float MinSpeed = 6f;

		float lastFall;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.LandingDust ?? true);

		public override void PostUpdate()
		{
			if (Main.dedServ)
				return;
			float fall = Player.velocity.Y;
			if (Enabled && lastFall >= MinSpeed && fall == 0f && Player.gravDir == 1f && !Player.mount.Active && !Player.pulley && !Player.dead && Player.grappling[0] < 0)
				Puff(lastFall);
			lastFall = fall;
		}

		void Puff(float speed)
		{
			int count = (int)((1 + (speed - MinSpeed) * 0.8f) * JuicyConfig.Strength);
			var feet = new Vector2(Player.position.X, Player.position.Y + Player.height - 2f);
			for (int i = 0; i < System.Math.Min(count, 6); i++)
				Collision.HitTiles(feet, new Vector2(0f, speed), Player.width, 4);
		}
	}
}
