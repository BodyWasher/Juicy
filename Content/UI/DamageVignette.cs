using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace JuicyMod.Content.UI
{
	public class DamageVignette : ModSystem
	{
		const double Life = 0.45;
		const int Res = 128;
		const float Band = 0.28f;

		static Texture2D texture;
		static int texW, texH;
		static double start = double.NaN;
		static float power;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.DamageVignette ?? true);

		public static void Hurt(float ratio)
		{
			if (Main.dedServ || !Enabled)
				return;
			float p = MathHelper.Clamp(0.25f + ratio * 2.5f, 0.25f, 1f) * System.Math.Min(1f, JuicyConfig.Strength);
			double now = FrameTime.GameClock;
			if (!double.IsNaN(start) && now - start < Life)
				p = System.Math.Max(p, power * (float)(1.0 - (now - start) / Life));
			power = p;
			start = now;
		}

		public override void Unload()
		{
			var t = texture;
			texture = null;
			if (t != null)
				Main.QueueMainThreadAction(t.Dispose);
		}

		static Texture2D Texture(int width, int height)
		{
			if (texture != null && texW == width && texH == height)
				return texture;
			texture?.Dispose();
			texW = width;
			texH = height;
			int w = Res, h = System.Math.Max(16, (int)System.MathF.Round(Res * height / (float)width));
			if (h > Res)
			{
				h = Res;
				w = System.Math.Max(16, (int)System.MathF.Round(Res * width / (float)height));
			}
			float m = System.Math.Min(width, height);
			var data = new Color[w * h];
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					float px = (x + 0.5f) / w * width, py = (y + 0.5f) / h * height;
					float ax = Edge(System.Math.Min(px, width - px) / m), ay = Edge(System.Math.Min(py, height - py) / m);
					float a = 1f - (1f - ax) * (1f - ay);
					data[y * w + x] = Color.White * a;
				}
			texture = new Texture2D(Main.graphics.GraphicsDevice, w, h);
			texture.SetData(data);
			return texture;
		}

		static float Edge(float d)
		{
			float t = MathHelper.Clamp(1f - d / Band, 0f, 1f);
			return t * t * (3f - 2f * t);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			layers.Insert(0, new LegacyGameInterfaceLayer("JuicyMod: Damage Vignette", () =>
			{
				Draw(Main.spriteBatch);
				return true;
			}, InterfaceScaleType.UI));
		}

		static void Draw(SpriteBatch spriteBatch)
		{
			if (double.IsNaN(start) || Main.gameMenu)
				return;
			double t = (FrameTime.GameClock - start) / Life;
			if (t >= 1.0)
			{
				start = double.NaN;
				return;
			}
			float fade = (float)(1.0 - t);
			fade *= fade;
			var view = Main.graphics.GraphicsDevice.Viewport;
			int width = view.Width, height = view.Height;
			if (width <= 0 || height <= 0 || !BatchState.Available)
				return;
			var tex = Texture(width, height);
			var state = BatchState.Of(spriteBatch);
			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity);
			spriteBatch.Draw(tex, new Rectangle(0, 0, width, height), new Color(170, 10, 10) * (0.85f * power * fade));
			spriteBatch.End();
			state.Begin(spriteBatch);
		}
	}

	public class DamageVignettePlayer : ModPlayer
	{
		public override void OnHurt(Player.HurtInfo info)
		{
			if (Player.whoAmI == Main.myPlayer)
				DamageVignette.Hurt(info.Damage / (float)System.Math.Max(1, Player.statLifeMax2));
		}
	}
}
