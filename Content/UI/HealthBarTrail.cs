using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace JuicyMod.Content.UI
{
	public class BarTrail
	{
		const double Hold = 0.18;
		const float Speed = 15f;
		const double FlashTime = 0.12;

		float trail = -1f, last = -1f;
		double holdUntil, time = double.NaN, flashAt = double.NegativeInfinity;

		public float Flash
		{
			get
			{
				float f = 1f - (float)((FrameTime.Now - flashAt) / FlashTime);
				return f <= 0f ? 0f : f * f;
			}
		}

		public float Update(float life)
		{
			double now = FrameTime.Now;
			float dt = double.IsNaN(time) ? 0f : (float)System.Math.Clamp(now - time, 0.0, 0.1);
			time = now;
			if (trail < 0f || life >= trail)
				trail = life;
			else
			{
				if (life < last)
				{
					flashAt = now;
					if (trail - last < 0.5f && now >= holdUntil)
						holdUntil = now + Hold;
				}
				if (now >= holdUntil)
				{
					trail += (life - trail) * (1f - System.MathF.Exp(-Speed * dt));
					if (trail - life < 0.5f)
						trail = life;
				}
			}
			last = life;
			return trail;
		}
	}

	public class HealthBarTrail : GlobalNPC
	{
		public override bool InstancePerEntity => true;

		public readonly BarTrail Trail = new();

		public static NPC Current;

		public static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.HealthBarTrail ?? true);

		public override void PostAI(NPC npc)
		{
			if (!Main.dedServ && Enabled)
				Trail.Update(npc.life);
		}

		public override bool? DrawHealthBar(NPC npc, byte hbPosition, ref float scale, ref Vector2 position)
		{
			Current = npc;
			return null;
		}
	}

	public class BossBarTrail : GlobalBossBar
	{
		static readonly Dictionary<int, BarTrail> trails = new();

		public override void PostDraw(SpriteBatch spriteBatch, NPC npc, BossBarDrawParams drawParams)
		{
			if (!HealthBarTrail.Enabled || npc == null || drawParams.LifeMax <= 0f || drawParams.BarTexture != Main.Assets.Request<Texture2D>("Images/UI/UI_BossBar").Value)
				return;
			if (!trails.TryGetValue(npc.whoAmI, out var t))
				trails[npc.whoAmI] = t = new BarTrail();
			float trail = t.Update(drawParams.Life);
			int from = Width(drawParams.Life / drawParams.LifeMax), to = Width(trail / drawParams.LifeMax);
			var fill = Utils.CenteredRectangle(drawParams.BarCenter, new Vector2(456f, 22f)).TopLeft();
			var pixel = TextureAssets.MagicPixel.Value;
			if (to > from)
				spriteBatch.Draw(pixel, new Rectangle((int)fill.X + from, (int)fill.Y, to - from, 22), Color.White);
			float flash = t.Flash;
			if (flash > 0f)
				spriteBatch.Draw(pixel, new Rectangle((int)fill.X, (int)fill.Y, System.Math.Max(from, to), 22), Color.White * (flash * 0.4f));
		}

		static int Width(float pct)
		{
			int w = (int)(456f * MathHelper.Clamp(pct, 0f, 1f));
			return w - w % 2;
		}

		public static void Clear() => trails.Clear();
	}

	public class HealthBarTrailSystem : ModSystem
	{
		public override void Load()
		{
			if (!Main.dedServ)
				On_Main.DrawHealthBar += DrawHealthBar;
		}

		public override void OnWorldUnload() => BossBarTrail.Clear();

		static void DrawHealthBar(On_Main.orig_DrawHealthBar orig, Main self, float X, float Y, int Health, int MaxHealth, float alpha, float scale, bool noFlip)
		{
			if (JuicyConfig.On && (JuicyConfig.Instance?.BrightHealthBars ?? true))
				alpha = 1f;
			orig(self, X, Y, Health, MaxHealth, alpha, scale, noFlip);
			var npc = HealthBarTrail.Current;
			HealthBarTrail.Current = null;
			if (npc == null || !HealthBarTrail.Enabled || MaxHealth <= 0 || npc.life != Health || npc.lifeMax != MaxHealth || !npc.TryGetGlobalNPC(out HealthBarTrail g))
				return;
			float trail = g.Trail.Update(Health);
			int from = System.Math.Max(3, (int)(36f * Health / MaxHealth));
			int to = (int)(36f * MathHelper.Clamp(trail / MaxHealth, 0f, 1f));
			float flash = g.Trail.Flash;
			if (to <= from && flash <= 0f)
				return;
			var effect = FlashShader.Get(1f, Color.White);
			if (effect == null || !BatchState.Available)
				return;
			float x = X - 18f * scale, y = Y;
			if (Main.LocalPlayer.gravDir == -1f && !noFlip)
			{
				y -= Main.screenPosition.Y;
				y = Main.screenPosition.Y + Main.screenHeight - y;
			}
			var tex = TextureAssets.Hb1.Value;
			var at = new Vector2(x - Main.screenPosition.X, y - Main.screenPosition.Y);
			var sb = Main.spriteBatch;
			var state = BatchState.Of(sb);
			sb.End();
			state.Begin(sb, effect);
			if (to > from)
				sb.Draw(tex, at + new Vector2(from * scale, 0f), new Rectangle(from, 0, to - from, tex.Height), Color.White * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
			if (flash > 0f)
				sb.Draw(tex, at, new Rectangle(0, 0, System.Math.Max(from, to), tex.Height), Color.White * (alpha * flash * 0.85f), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
			sb.End();
			state.Begin(sb);
		}
	}
}
