using System;
using System.Text;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.UI
{
	public class CursorItem : ModSystem
	{
		public class Settings
		{
			[JsonProperty("tilt")] public float Tilt = 1f;
			[JsonProperty("maxTilt")] public float MaxTilt = 20f;
			[JsonProperty("stiffness")] public float Stiffness = 240f;
			[JsonProperty("damping")] public float Damping = 17f;
			[JsonProperty("smooth")] public float Smooth = 0.04f;
			[JsonProperty("stretch")] public float Stretch = 0f;
			[JsonProperty("maxStretch")] public float MaxStretch = 0.1f;
			[JsonProperty("follow")] public float Follow = 900f;
			[JsonProperty("followDamping")] public float FollowDamping = 48f;
			[JsonProperty("maxLag")] public float MaxLag = 6f;
			[JsonProperty("grab")] public float[] Grab = { 6f, 6f };
		}

		const float Step = 1f / 120f;
		const float MaxFrame = 0.05f;
		const int EmptyGrace = 3;

		static Settings cfg;
		static Vector2 velocity, lagPos, lagVel;
		static float angle, spin;
		static double stamp;
		static bool fresh = true;
		static int heldType, emptyTicks;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.CursorItem ?? true) && BatchState.Available;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			cfg = JsonConvert.DeserializeObject<Settings>(Encoding.UTF8.GetString(Mod.GetFileBytes("Assets/Animations/cursor_item.json"))) ?? new Settings();
		}

		public override void Unload() => cfg = null;

		public override void UpdateUI(GameTime gameTime)
		{
			int type = Main.mouseItem == null || Main.mouseItem.IsAir ? 0 : Main.mouseItem.type;
			if (type == 0)
			{
				if (++emptyTicks >= EmptyGrace)
					fresh = true;
				return;
			}
			if (type != heldType)
				fresh = true;
			heldType = type;
			emptyTicks = 0;
		}

		public static Matrix? Transform(float extra)
		{
			if (!Enabled || cfg == null)
			{
				fresh = true;
				return null;
			}
			var mouse = new Vector2(Main.mouseX, Main.mouseY);
			double now = FrameTime.Now;
			float dt = (float)Math.Min(now - stamp, MaxFrame);
			stamp = now;
			if (fresh)
			{
				fresh = false;
				lagPos = mouse;
				velocity = lagVel = Vector2.Zero;
				angle = spin = 0f;
				dt = 0f;
			}
			float k = JuicyConfig.Strength;
			if (dt > 0f)
			{
				float limit = MathHelper.ToRadians(cfg.MaxTilt);
				float blend = 1f - MathF.Exp(-Step / Math.Max(cfg.Smooth, 0.001f));
				for (float left = dt; left > 0f; left -= Step)
				{
					float h = Math.Min(Step, left);
					lagVel += (cfg.Follow * (mouse - lagPos) - cfg.FollowDamping * lagVel) * h;
					lagPos += lagVel * h;
					velocity = Vector2.Lerp(velocity, lagVel, blend * h / Step);
					float target = MathHelper.Clamp(MathHelper.ToRadians(velocity.X / 60f * cfg.Tilt * k), -limit, limit);
					spin += (cfg.Stiffness * (target - angle) - cfg.Damping * spin) * h;
					angle += spin * h;
				}
			}
			var offset = lagPos - mouse;
			float maxLag = cfg.MaxLag * k;
			if (offset.Length() > maxLag)
				offset = maxLag > 0f ? Vector2.Normalize(offset) * maxLag : Vector2.Zero;
			float stretch = Math.Min(velocity.Length() / 60f * cfg.Stretch * k, cfg.MaxStretch);
			float rotation = angle + extra;
			if (Math.Abs(rotation) < 0.0005f && stretch < 0.0005f && offset.LengthSquared() < 0.01f)
				return null;
			var pivot = mouse + (cfg.Grab is { Length: >= 2 } ? new Vector2(cfg.Grab[0], cfg.Grab[1]) : Vector2.Zero);
			float dir = velocity == Vector2.Zero ? 0f : velocity.ToRotation();
			return Matrix.CreateTranslation(-pivot.X, -pivot.Y, 0f)
				* Matrix.CreateRotationZ(-dir) * Matrix.CreateScale(1f + stretch, 1f / (1f + stretch), 1f) * Matrix.CreateRotationZ(dir)
				* Matrix.CreateRotationZ(rotation)
				* Matrix.CreateTranslation(pivot.X + offset.X, pivot.Y + offset.Y, 0f);
		}
	}
}
