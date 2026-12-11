using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class TreeChop : ModSystem
	{
		const float ShakeAmplitude = 1f;
		const float ShakeFrequency = 1.6f;
		const float ShakeDecay = 0.25f;
		const int MaxHeight = 60;
		const float BreakDelay = 1.5f;
		const float PopTicks = 5f;
		const float TrunkTicks = 8f;
		const float TrunkPixels = 1f;

		class Shake
		{
			public int X, Top, Bottom, Dir;
			public double Since;
		}

		class Piece
		{
			public Texture2D Texture;
			public Rectangle Source;
			public Vector2 Corner;
			public SpriteEffects Effects;
			public Point Tile;
			public float Tick;
			public bool Burst;
		}

		static readonly List<Shake> shakes = new();
		static readonly List<Piece> pieces = new();

		public override void Load()
		{
			if (Main.dedServ)
				return;
			On_HitTile.AddDamage += AddDamage;
			On_TileDrawing.GetWindCycle += GetWindCycle;
			IL_TileDrawing.DrawTrees += PatchDrawTrees;
		}

		public override void Unload()
		{
			shakes.Clear();
			pieces.Clear();
		}

		public override void OnWorldUnload()
		{
			shakes.Clear();
			pieces.Clear();
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.TreeChop ?? true);

		public static bool Trunk(int x, int y)
		{
			if (!WorldGen.InWorld(x, y))
				return false;
			var t = Main.tile[x, y];
			return t.HasTile && TileID.Sets.IsATreeTrunk[t.TileType];
		}

		static bool Foliage(int x, int y)
		{
			var t = Main.tile[x, y];
			return t.TileType == TileID.PalmTree || t.TileFrameY >= 198 && t.TileFrameX >= 22;
		}

		static int AddDamage(On_HitTile.orig_AddDamage orig, HitTile self, int tileId, int damageAmount, bool updateAmount)
		{
			int result = orig(self, tileId, damageAmount, updateAmount);
			if (!Enabled || self != Main.LocalPlayer?.hitTile)
				return result;
			var data = self.data[tileId];
			if (data == null || !Trunk(data.X, data.Y))
				return result;
			int x = data.X, top = data.Y, bottom = data.Y;
			while (data.Y - top < MaxHeight && Trunk(x, top - 1))
				top--;
			while (bottom - data.Y < MaxHeight && Trunk(x, bottom + 1))
				bottom++;
			shakes.RemoveAll(s => s.X == x);
			shakes.Add(new Shake { X = x, Top = top - 1, Bottom = bottom, Dir = Main.LocalPlayer.Center.X < x * 16 + 8 ? 1 : -1, Since = FrameTime.GameClock });
			return result;
		}

		static int drawX, drawY;

		static void PatchDrawTrees(ILContext il)
		{
			var c = new ILCursor(il);
			var target = typeof(TreeChop).GetMethod(nameof(DrawShifted), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
			while (c.TryGotoNext(i => (i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is Mono.Cecil.MethodReference m && m.Name == "Draw" && m.DeclaringType.Name == "SpriteBatch" && m.Parameters.Count == 9 && m.Parameters[6].ParameterType.Name == "Single"))
			{
				c.Next.OpCode = OpCodes.Call;
				c.Next.Operand = il.Import(target);
				c.Index++;
			}
		}

		static void DrawShifted(SpriteBatch sb, Texture2D texture, Vector2 position, Rectangle? source, Color color, float rotation, Vector2 origin, float scale, SpriteEffects effects, float depth)
		{
			sb.Draw(texture, position + new Vector2(Offset(drawX, drawY), 0f), source, color, rotation, origin, scale, effects, depth);
		}

		static float Offset(int x, int y)
		{
			if (shakes.Count == 0)
				return 0f;
			foreach (var s in shakes)
				if (System.Math.Abs(x - s.X) <= 1 && y >= s.Top && y <= s.Bottom)
					return TrunkOffset(s, (float)((FrameTime.GameClock - s.Since) * 60.0));
			return 0f;
		}

		static float GetWindCycle(On_TileDrawing.orig_GetWindCycle orig, TileDrawing self, int x, int y, double windCounter)
		{
			drawX = x;
			drawY = y;
			float value = orig(self, x, y, windCounter);
			if (shakes.Count == 0)
				return value;
			foreach (var s in shakes)
			{
				if (System.Math.Abs(x - s.X) > 1 || y < s.Top - 1 || y > s.Bottom)
					continue;
				float t = (float)((FrameTime.GameClock - s.Since) * 60.0);
				value += s.Dir * ShakeAmplitude * JuicyConfig.Strength * System.MathF.Exp(-t * ShakeDecay) * System.MathF.Sin(t * ShakeFrequency);
				break;
			}
			return value;
		}

		public static void Capture(int i, int j)
		{
			if (Main.dedServ || !Enabled || !Trunk(i, j))
				return;
			shakes.RemoveAll(s => System.Math.Abs(i - s.X) <= 1 && j >= s.Top && j <= s.Bottom);
			var t = Main.tile[i, j];
			var renderer = Main.instance.TilesRenderer;
			var tex = renderer.GetTileDrawTexture(t, i, j);
			if (tex == null)
				return;
			short fx = t.TileFrameX, fy = t.TileFrameY;
			renderer.GetTileDrawData(i, j, t, t.TileType, ref fx, ref fy, out int w, out int h, out int top, out _, out int addX, out int addY, out var effects, out _, out _, out _);
			pieces.Add(new Piece
			{
				Texture = tex,
				Source = new Rectangle(fx + addX, fy + addY, w, h),
				Corner = new Vector2(i * 16 - (w - 16) / 2, j * 16 + top),
				Effects = effects,
				Tile = new Point(i, j),
				Tick = float.NaN,
			});
		}

		public override void PostUpdateEverything()
		{
			if (shakes.Count > 0)
			{
				double now = FrameTime.GameClock;
				shakes.RemoveAll(s => (now - s.Since) * 60.0 * ShakeDecay > 6.0 && (now - s.Since) * 60.0 > TrunkTicks || !Trunk(s.X, s.Bottom));
			}
		}

		static float TrunkOffset(Shake s, float t)
		{
			if (t >= TrunkTicks)
				return 0f;
			float u = t / TrunkTicks;
			return System.MathF.Round(s.Dir * TrunkPixels * JuicyConfig.Strength * System.MathF.Sin(u * System.MathF.PI * 3f) * (1f - u));
		}

		static void DrawTrunks(SpriteBatch sb)
		{
			bool begun = false;
			foreach (var s in shakes)
			{
				float t = (float)((FrameTime.GameClock - s.Since) * 60.0);
				float dx = TrunkOffset(s, t);
				if (dx == 0f)
					continue;
				if (!begun)
				{
					sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
					begun = true;
				}
				for (int y = s.Top + 1; y <= s.Bottom; y++)
					for (int x = s.X - 1; x <= s.X + 1; x++)
						if (Trunk(x, y) && !Foliage(x, y))
							DrawTile(sb, x, y, dx);
			}
			if (begun)
				sb.End();
		}

		static void DrawTile(SpriteBatch sb, int i, int j, float dx)
		{
			var t = Main.tile[i, j];
			var renderer = Main.instance.TilesRenderer;
			var tex = renderer.GetTileDrawTexture(t, i, j);
			if (tex == null)
				return;
			short fx = t.TileFrameX, fy = t.TileFrameY;
			renderer.GetTileDrawData(i, j, t, t.TileType, ref fx, ref fy, out int w, out int h, out int top, out _, out int addX, out int addY, out var effects, out _, out _, out _);
			var pos = new Vector2(i * 16 - (w - 16) / 2 + dx, j * 16 + top) - Main.screenPosition;
			sb.Draw(tex, pos, new Rectangle(fx + addX, fy + addY, w, h), Lighting.GetColor(i, j), 0f, Vector2.Zero, 1f, effects, 0f);
		}

		public override void PostDrawTiles()
		{
			if (shakes.Count > 0)
				DrawTrunks(Main.spriteBatch);
			if (pieces.Count == 0)
				return;
			Schedule();
			float step = FrameTime.Game * 60f;
			var sb = Main.spriteBatch;
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			for (int k = pieces.Count - 1; k >= 0; k--)
			{
				var p = pieces[k];
				p.Tick += step;
				if (p.Tick >= 0f && !p.Burst)
				{
					p.Burst = true;
					Burst(p);
				}
				if (p.Tick >= PopTicks)
				{
					pieces.RemoveAt(k);
					continue;
				}
				float u = p.Tick <= 0f ? 0f : p.Tick / PopTicks;
				float scale = 1f - u * u * 0.6f;
				var light = Lighting.GetColor(p.Tile.X, p.Tile.Y) * (1f - u * u);
				var center = new Vector2(p.Source.Width, p.Source.Height) * 0.5f;
				sb.Draw(p.Texture, p.Corner + center - Main.screenPosition, p.Source, light, 0f, center, scale, p.Effects, 0f);
			}
			sb.End();
		}

		static void Schedule()
		{
			var fresh = pieces.FindAll(p => float.IsNaN(p.Tick));
			if (fresh.Count == 0)
				return;
			var bottoms = new Dictionary<int, int>();
			foreach (var p in fresh)
				if (!bottoms.TryGetValue(p.Tile.X, out int b) || p.Tile.Y > b)
					bottoms[p.Tile.X] = p.Tile.Y;
			foreach (var p in fresh)
				p.Tick = -(bottoms[p.Tile.X] - p.Tile.Y) * BreakDelay;
		}

		static void Burst(Piece p)
		{
			int count = JuicyConfig.Strength <= 0f ? 0 : 6;
			var pos = p.Tile.ToWorldCoordinates(0f, 0f);
			for (int n = 0; n < count; n++)
			{
				var d = Dust.NewDustDirect(pos, 16, 16, DustID.WoodFurniture, Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-3f, -0.5f), 0, default, Main.rand.NextFloat(0.9f, 1.3f));
				d.noGravity = false;
			}
		}
	}

	public class TreeBreak : GlobalTile
	{

		public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
		{
			if (!fail && !effectOnly)
				TreeChop.Capture(i, j);
		}
	}
}
