using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using JuicyMod.Common.Configs;
using Terraria;
using Terraria.ID;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace JuicyMod.Content.Screen
{
	public class WorldLight : ModSystem
	{
		internal const string KeyHigh = "JuicyMod:WorldLightHigh", KeyLow = "JuicyMod:WorldLightLow";
		const int Down = 4;

		static Asset<Effect> fx;
		static RenderTarget2D mask, half;
		static Vector2 maskOrigin, maskSize;
		static bool ready;
		static float presence;

		public static bool Ours => !ModLoader.HasMod("Lights") && !ModLoader.HasMod("Starborn");

		static Rectangle View {
			get {
				Vector2 size = new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom;
				Vector2 c = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) / 2f;
				return new Rectangle((int)(c.X - size.X / 2f), (int)(c.Y - size.Y / 2f), (int)size.X, (int)size.Y);
			}
		}

		static float Window(float a, float b, float t) => MathHelper.Clamp((t - a) / (b - a), 0, 1);

		static bool Allowed {
			get {
				return !Main.gameMenu && Lighting.NotRetro && JuicyConfig.On && (JuicyConfig.Instance?.WorldRays ?? true) && Ours;
			}
		}

		public override void Load() {
			if (Main.dedServ) return;
			fx = ModContent.Request<Effect>("JuicyMod/Assets/Effects/WorldLight");
			Filters.Scene[KeyHigh] = new Filter(new LightShader(fx, "High", false), EffectPriority.High);
			Filters.Scene[KeyLow] = new Filter(new LightShader(fx, "Low", true), EffectPriority.High);
			Main.OnPreDraw += Prepare;
		}

		public override void Unload() {
			Main.OnPreDraw -= Prepare;
			var m = mask;
			var h = half;
			var w = wedge;
			mask = half = null;
			wedge = null;
			fx = null;
			Main.QueueMainThreadAction(() => { m?.Dispose(); h?.Dispose(); w?.Dispose(); });
		}

		static float OpacityFor(bool isLow) => ready && (isLow ? LowActive : HighActive) ? presence : 0f;

		static void SyncOpacity() {
			Filters.Scene[KeyHigh]?.GetShader()?.UseOpacity(OpacityFor(false));
			Filters.Scene[KeyLow]?.GetShader()?.UseOpacity(OpacityFor(true));
		}

		public override void OnWorldUnload() {
			presence = 0f;
			ready = false;
			if (Main.dedServ) return;
			SyncOpacity();
			foreach (string k in new[] { KeyHigh, KeyLow })
				if (Filters.Scene[k]?.IsActive() == true) Filters.Scene.Deactivate(k);
		}

		public override void PostUpdateEverything() {
			if (Main.dedServ) return;
			Player p = Main.LocalPlayer;
			bool surface = p != null && p.active && (p.ZoneOverworldHeight || p.ZoneSkyHeight);
			presence = MathHelper.Clamp(presence + (Allowed && surface ? 1f : -1f) / 60f, 0f, 1f);
		}

		const int Margin = 480;

		static void Prepare(GameTime time) {
			ready = false;
			try {
				if (presence <= 0f || Main.gameMenu || fx == null || !fx.IsLoaded || Main.screenWidth <= 0 || Main.screenHeight <= 0) return;
				var gd = Main.graphics.GraphicsDevice;
				Rectangle view = View;
				view.Inflate(Margin, Margin);
				int sx = (int)Math.Floor(view.X / 64f) * 64, sy = (int)Math.Floor(view.Y / 64f) * 64;
				view = new Rectangle(sx, sy, view.Width + view.X - sx + 64, view.Height + view.Y - sy + 64);
				int w = Math.Max(1, view.Width / Down), h = Math.Max(1, view.Height / Down);
				if (mask == null || mask.IsDisposed || half == null || half.IsDisposed || mask.Width < w || mask.Height < h) {
					mask?.Dispose();
					half?.Dispose();
					mask = new RenderTarget2D(gd, w + 32, h + 32, false, SurfaceFormat.Color, DepthFormat.None);
					half = new RenderTarget2D(gd, mask.Width / 2, mask.Height / 2, false, SurfaceFormat.Color, DepthFormat.None);
				}
				maskOrigin = new Vector2(view.X, view.Y);
				maskSize = new Vector2(mask.Width, mask.Height) * Down;
				var sb = Main.spriteBatch;
				var old = gd.GetRenderTargets();
				gd.SetRenderTarget(mask);
				gd.Clear(Color.Transparent);
				sb.Begin(SpriteSortMode.Deferred, Max, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
				DrawBlockers(sb, view);
				sb.End();
				Halve(gd, sb, mask, half);
				gd.SetRenderTargets(old);
				ready = true;
			}
			finally {
				SyncOpacity();
			}
		}

		static readonly BlendState Max = new() {
			ColorBlendFunction = BlendFunction.Max, AlphaBlendFunction = BlendFunction.Max,
			ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One,
		};
		static readonly Color Blocker = new(255, 0, 255, 255), SolidOnly = new(0, 0, 255, 0), FoliageBlocker = new(255, 0, 0, 255), WallBehind = new(0, 255, 0, 0);

		static void Halve(GraphicsDevice gd, SpriteBatch sb, RenderTarget2D from, RenderTarget2D to) {
			gd.SetRenderTarget(to);
			gd.Clear(Color.Transparent);
			sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
			sb.Draw(from, new Rectangle(0, 0, to.Width, to.Height), Color.White);
			sb.End();
		}

		static void Quad(SpriteBatch sb, float x, float y, float w, float h, Color? c = null) =>
			sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, new Vector2(x, y), new Rectangle(0, 0, 1, 1), c ?? Blocker, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);

		static void DrawBlockers(SpriteBatch sb, Rectangle view) {
			int x0 = Math.Max(1, view.X / 16), x1 = Math.Min(Main.maxTilesX - 2, view.Right / 16 + 1);
			int y0 = Math.Max(1, view.Y / 16), y1 = Math.Min(Main.maxTilesY - 2, view.Bottom / 16 + 1);
			float k = 16f / Down, ox = view.X / (float)Down, oy = view.Y / (float)Down;
			for (int y = y0; y <= y1; y++) {
				int wrun = -1;
				for (int x = x0; x <= x1 + 1; x++) {
					bool wall = x <= x1 && Main.tile[x, y].WallType != WallID.None;
					if (wall && wrun < 0) wrun = x;
					else if (!wall && wrun >= 0) {
						Quad(sb, wrun * k - ox, y * k - oy, (x - wrun) * k, k, WallBehind);
						wrun = -1;
					}
				}
				int run = -1, nrun = -1;
				for (int x = x0; x <= x1 + 1; x++) {
					bool solid = false, natSolid = false;
					if (x <= x1) {
						Tile t = Main.tile[x, y];
						bool anySolid = t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
						if (anySolid) {
							bool nat = Natural(t.TileType);
							if (t.Slope != SlopeType.Solid || t.IsHalfBlock)
								Shaped(sb, t, x * k - ox, y * k - oy, k, nat ? SolidOnly : Blocker);
							else if (nat) natSolid = true;
							else solid = true;
						}
						if (t.HasTile && (SmallShade(t.TileType) || t.TileType == TileID.Cactus || t.TileType == TileID.Sunflower)) Outline(sb, t, x, y, k, ox, oy);
						if (t.HasTile && (Terraria.ID.TileID.Sets.IsATreeTrunk[t.TileType] || t.TileType == Terraria.ID.TileID.PalmTree))
							Tree(sb, t, x, y, k, ox, oy);
					}
					if (solid && run < 0) run = x;
					else if (!solid && run >= 0) {
						Quad(sb, run * k - ox, y * k - oy, (x - run) * k, k, Blocker);
						run = -1;
					}
					if (natSolid && nrun < 0) nrun = x;
					else if (!natSolid && nrun >= 0) {
						Quad(sb, nrun * k - ox, y * k - oy, (x - nrun) * k, k, SolidOnly);
						nrun = -1;
					}
				}
			}
		}

		static bool SmallShade(int type) => type == TileID.Plants || type == TileID.Plants2 || type == TileID.JunglePlants || type == TileID.JunglePlants2 || type == TileID.CorruptPlants
			|| type == TileID.CrimsonPlants || type == TileID.HallowedPlants || type == TileID.HallowedPlants2 || type == TileID.MushroomPlants || type == TileID.AshPlants
			|| type == TileID.SmallPiles || type == TileID.LargePiles || type == TileID.LargePiles2;

		static void Outline(SpriteBatch sb, Tile t, int x, int y, float k, float ox, float oy) {
			Main.instance.LoadTiles(t.TileType);
			var tex = Terraria.GameContent.TextureAssets.Tile[t.TileType];
			if (tex == null || !tex.IsLoaded) return;
			sb.Draw(tex.Value, new Vector2(x * k - ox, y * k - oy), new Rectangle(t.TileFrameX, t.TileFrameY, 16, 16), FoliageBlocker, 0f, Vector2.Zero, 1f / Down, SpriteEffects.None, 0f);
		}

		static bool[] natural;

		static bool Natural(int type) {
			if (natural == null || natural.Length != TileLoader.TileCount) {
				natural = new bool[TileLoader.TileCount];
				foreach (int t in new int[] { TileID.Dirt, TileID.Mud, TileID.ClayBlock, TileID.Silt, TileID.Slush, TileID.SnowBlock, TileID.Ash, TileID.Stone, TileID.Sand,
					TileID.HardenedSand, TileID.Sandstone, TileID.Marble, TileID.Granite, TileID.Grass, TileID.JungleGrass, TileID.MushroomGrass, TileID.Hive, TileID.AshGrass,
					TileID.Meteorite, TileID.Hellstone, TileID.Cloud, TileID.RainCloud })
					natural[t] = true;
				for (int t = 0; t < natural.Length; t++)
					if (TileID.Sets.Grass[t] || TileID.Sets.Ore[t] || TileID.Sets.Conversion.Stone[t] || TileID.Sets.Conversion.Sand[t] || TileID.Sets.Conversion.Sandstone[t]
						|| TileID.Sets.Conversion.HardenedSand[t] || TileID.Sets.Conversion.Ice[t] || TileID.Sets.Conversion.Moss[t] || Main.tileMoss[t])
						natural[t] = true;
			}
			return natural[type];
		}

		static Texture2D wedge;

		static void Shaped(SpriteBatch sb, Tile t, float x, float y, float k, Color color) {
			if (t.IsHalfBlock) { Quad(sb, x, y + k * 0.5f, k, k * 0.5f, color); return; }
			if (wedge == null || wedge.IsDisposed) wedge = Wedge();
			SpriteEffects fx = t.Slope switch {
				SlopeType.SlopeDownRight => SpriteEffects.FlipHorizontally,
				SlopeType.SlopeUpRight => SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically,
				SlopeType.SlopeUpLeft => SpriteEffects.FlipVertically,
				_ => SpriteEffects.None,
			};
			sb.Draw(wedge, new Vector2(x, y), null, color, 0f, Vector2.Zero, k / 16f, fx, 0f);
		}

		static Texture2D Wedge() {
			var tex = new Texture2D(Main.graphics.GraphicsDevice, 16, 16);
			var data = new Color[256];
			for (int y = 0; y < 16; y++)
				for (int x = 0; x < 16; x++)
					data[y * 16 + x] = y >= x ? Color.White : Color.Transparent;
			tex.SetData(data);
			return tex;
		}

		static void Tree(SpriteBatch sb, Tile t, int x, int y, float k, float ox, float oy) {
			int fx = t.TileFrameX, fy = t.TileFrameY;
			if (Leafy(t.TileType) && fy >= 198 && (fx == 44 || fx == 66)) {
				Branch(sb, x, y, fx == 44, k, ox, oy);
				return;
			}
			int tall = 1;
			for (int q = 1; q <= 3 && tall < 4; q++) {
				if (y - q > 0 && Main.tile[x, y - q].HasTile && Main.tile[x, y - q].TileType == t.TileType) tall++;
				if (y + q < Main.maxTilesY && Main.tile[x, y + q].HasTile && Main.tile[x, y + q].TileType == t.TileType) tall++;
			}
			if (tall < 4) return;
			Quad(sb, x * k - ox + k * 0.2f, y * k - oy, k * 0.6f, k, FoliageBlocker);
			Crown(sb, x, y, k, ox, oy);
		}

		static bool Leafy(int type) => type == TileID.Trees || type == TileID.VanityTreeSakura || type == TileID.VanityTreeYellowWillow || type == TileID.TreeAsh
			|| type >= TileID.TreeTopaz && type <= TileID.TreeAmber;

		static bool Foliage(int type, int x, int y, int side, ref int frame, ref int style, out int w, out int h) {
			if (type == TileID.Trees) return WorldGen.GetCommonTreeFoliageData(x, y, side, ref frame, ref style, out _, out w, out h);
			if (type == TileID.VanityTreeSakura || type == TileID.VanityTreeYellowWillow) return WorldGen.GetVanityTreeFoliageData(x, y, side, ref frame, ref style, out _, out w, out h);
			if (type == TileID.TreeAsh) return WorldGen.GetAshTreeFoliageData(x, y, side, ref frame, ref style, out _, out w, out h);
			return WorldGen.GetGemTreeFoliageData(x, y, side, ref frame, ref style, out _, out w, out h);
		}

		static void Branch(SpriteBatch sb, int x, int y, bool left, float k, float ox, float oy) {
			Tile t = Main.tile[x, y];
			int frame = t.TileFrameY == 220 ? 1 : t.TileFrameY == 242 ? 2 : 0, style = 0;
			if (!Foliage(t.TileType, x, y, left ? 1 : -1, ref frame, ref style, out _, out _)) return;
			if (style < 0 || style >= Terraria.GameContent.TextureAssets.TreeBranch.Length) return;
			var tex = Terraria.GameContent.TextureAssets.TreeBranch[style];
			if (tex == null || !tex.IsLoaded) return;
			Vector2 at = new Vector2(x * 16 + (left ? -24 : 0), y * 16 - 12) / Down - new Vector2(ox, oy);
			sb.Draw(tex.Value, at, new Rectangle(left ? 0 : 42, frame * 42, 40, 40), FoliageBlocker, 0f, Vector2.Zero, 1f / Down, SpriteEffects.None, 0f);
		}

		static void Crown(SpriteBatch sb, int x, int y, float k, float ox, float oy) {
			Tile t = Main.tile[x, y];
			if (!Leafy(t.TileType) || t.TileFrameX != 22 || t.TileFrameY < 198) return;
			int frame = t.TileFrameY == 220 ? 1 : t.TileFrameY == 242 ? 2 : 0, style = 0;
			if (!Foliage(t.TileType, x, y, 0, ref frame, ref style, out int fw, out int fh)) return;
			if (style < 0 || style >= Terraria.GameContent.TextureAssets.TreeTop.Length) return;
			var tex = Terraria.GameContent.TextureAssets.TreeTop[style];
			if (tex == null || !tex.IsLoaded) return;
			sb.Draw(tex.Value, new Vector2(x * k - ox + k * 0.5f, y * k - oy + k), new Rectangle(frame * (fw + 2), 0, fw, fh), FoliageBlocker, 0f,
				new Vector2(fw / 2f, fh), 1f / Down, SpriteEffects.None, 0f);
		}

		static Vector3 TimeTint(float amount) {
			Vector3 tint;
			if (Main.dayTime) {
				float t = (float)(Main.time / Main.dayLength);
				float edge = 1f - Window(0f, 0.2f, t) * (1f - Window(0.8f, 1f, t));
				tint = Vector3.Lerp(new Vector3(1.02f, 1.01f, 0.98f), new Vector3(1.08f, 0.96f, 0.86f), edge);
			}
			else tint = new Vector3(0.94f, 0.97f, 1.06f);
			return Vector3.Lerp(Vector3.One, tint, amount);
		}

		static void Sky(out Vector2 uv, out Vector3 color, out float strength) {
			double len = Main.dayTime ? Main.dayLength : Main.nightLength;
			float t = (float)(Main.time / len);
			uv = new Vector2(MathHelper.Lerp(-0.1f, 1.1f, t), 0.06f + (2f * t - 1f) * (2f * t - 1f) * 0.42f);
			float low = Math.Abs(2f * t - 1f);
			if (Main.dayTime) {
				color = Vector3.Lerp(new Vector3(1f, 0.93f, 0.75f), new Vector3(1f, 0.62f, 0.3f), low * low);
				strength = 1f - Window(0.88f, 1f, low) * 0.7f;
			}
			else {
				color = new Vector3(0.45f, 0.62f, 1f);
				strength = 2.1f * (1f - 0.67f * Window(2f / 3f, 1f, low));
			}
		}

		sealed class LightShader : ScreenShaderData
		{
			readonly bool isLow;

			public LightShader(Asset<Effect> fx, string pass, bool isLow) : base(fx, pass) => this.isLow = isLow;

			public override void Update(GameTime gameTime) {
				UseOpacity(OpacityFor(isLow));
				base.Update(gameTime);
			}

			public override void Apply() {
				var tune = JuicyConfig.Instance?.WorldLightTuning;
				Sky(out Vector2 uv, out Vector3 color, out float strength);
				Rectangle v = View;
				Shader.Parameters["viewOrigin"]?.SetValue(new Vector2(v.X, v.Y));
				Shader.Parameters["viewSize"]?.SetValue(new Vector2(v.Width, v.Height));
				Shader.Parameters["maskOrigin"]?.SetValue(maskOrigin);
				Shader.Parameters["maskSize"]?.SetValue(maskSize);
				Shader.Parameters["sunUV"]?.SetValue(uv);
				Shader.Parameters["sunColor"]?.SetValue(color);
				Shader.Parameters["rayStrength"]?.SetValue((tune?.RayStrength ?? 1f) * strength);
				Shader.Parameters["haze"]?.SetValue((tune?.Haze ?? 1f) * strength);
				double len = Main.dayTime ? Main.dayLength : Main.nightLength;
				float low = Math.Abs(2f * (float)(Main.time / len) - 1f);
				Shader.Parameters["rayLength"]?.SetValue(190f + 130f * low * low);
				Shader.Parameters["lightDir"]?.SetValue(Vector2.Normalize(new Vector2((uv.X - 0.5f) * 1.6f, uv.Y - 0.5f - 0.6f)));
				Shader.Parameters["glowAt"]?.SetValue(Main.dayTime ? 1f : 0f);
				Shader.Parameters["bloom"]?.SetValue(tune?.Bloom ?? 1f);
				Shader.Parameters["vignette"]?.SetValue(tune?.Vignette ?? 0.35f);
				Shader.Parameters["grade"]?.SetValue(TimeTint(tune?.TimeTint ?? 1f));
				if (ready) {
					UseImage(mask, 0, SamplerState.LinearClamp);
					UseImage(half, 1, SamplerState.LinearClamp);
				}
				UseOpacity(OpacityFor(isLow));
				base.Apply();
			}
		}

		internal static bool HighActive => presence > 0f && JuicyConfig.Instance?.WorldLightTuning?.Quality != WorldLightQuality.Low;
		internal static bool LowActive => presence > 0f && JuicyConfig.Instance?.WorldLightTuning?.Quality == WorldLightQuality.Low;
	}

	public class WorldLightScene : ModSceneEffect
	{
		public override bool IsSceneEffectActive(Player player) => !Main.dedServ && (WorldLight.HighActive || WorldLight.LowActive);

		public override void SpecialVisuals(Player player, bool isActive) {
			player.ManageSpecialBiomeVisuals(WorldLight.KeyHigh, isActive && WorldLight.HighActive);
			player.ManageSpecialBiomeVisuals(WorldLight.KeyLow, isActive && WorldLight.LowActive);
		}
	}
}
