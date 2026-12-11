using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class BlockAnimation : ModSystem
	{
		const int TailTicks = 6;

		class Active
		{
			public JuicyAnimation Anim;
			public bool Mirror;
			public float Tick;
			public bool Settling;
			public bool Separate;
		}

		static readonly Dictionary<Point, Active> active = new();
		static List<JuicyAnimation> place, hit;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			place = JuicyAnimationSet.Load(Mod, "Assets/Animations/block_place.json");
			hit = JuicyAnimationSet.Load(Mod, "Assets/Animations/block_hit.json");
			On_Player.PickTile += PickTile;
		}

		public override void Unload()
		{
			active.Clear();
			place = hit = null;
		}

		public override void OnWorldUnload() => active.Clear();

		static bool Animatable(int i, int j)
		{
			if (!WorldGen.InWorld(i, j))
				return false;
			var t = Main.tile[i, j];
			return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileFrameImportant[t.TileType] && !TileID.Sets.Platforms[t.TileType];
		}

		static readonly List<(Rectangle src, Vector2 at)> pieces = new();

		static List<(Rectangle src, Vector2 at)> Pieces(Tile t)
		{
			pieces.Clear();
			int fx = t.TileFrameX, fy = t.TileFrameY;
			var shape = t.BlockType;
			if (shape == BlockType.Solid || shape != BlockType.HalfBlock && TileID.Sets.HasSlopeFrames[t.TileType])
				pieces.Add((new Rectangle(fx, fy, 16, 16), Vector2.Zero));
			else if (shape == BlockType.HalfBlock)
				pieces.Add((new Rectangle(fx, fy, 16, 8), new Vector2(0f, 8f)));
			else
			{
				int slope = (int)shape - 1;
				for (int q = 0; q < 8; q++)
				{
					int x, y, sy, h;
					switch (slope)
					{
						case 1: x = 2 * q; y = 2 * q; sy = 0; h = 14 - 2 * q; break;
						case 2: x = 14 - 2 * q; y = 2 * q; sy = 0; h = 14 - 2 * q; break;
						case 3: x = 2 * q; y = 0; sy = 2 * q; h = 16 - 2 * q; break;
						default: x = 14 - 2 * q; y = 0; sy = 2 * q; h = 16 - 2 * q; break;
					}
					if (h > 0)
						pieces.Add((new Rectangle(fx + x, fy + sy, 2, h), new Vector2(x, y)));
				}
				int edge = slope <= 2 ? 14 : 0;
				pieces.Add((new Rectangle(fx, fy + edge, 16, 2), new Vector2(0f, edge)));
			}
			return pieces;
		}

		public static void Play(int i, int j, List<JuicyAnimation> set, bool mirror, bool separate)
		{
			if (set == null || set.Count == 0 || !Animatable(i, j))
				return;
			active[new Point(i, j)] = new Active { Anim = set[Main.rand.Next(set.Count)], Mirror = mirror, Separate = separate };
			Main.renderNow = true;
		}

		public static void PlayPlace(int i, int j)
		{
			if (JuicyConfig.On && (JuicyConfig.Instance?.BlockPlaceAnimation ?? true))
				Play(i, j, place, false, false);
		}

		static void PickTile(On_Player.orig_PickTile orig, Player self, int x, int y, int pickPower)
		{
			orig(self, x, y, pickPower);
			if (self.whoAmI == Main.myPlayer && JuicyConfig.On && (JuicyConfig.Instance?.BlockHitAnimation ?? true))
				Play(x, y, hit, self.Center.X > (x + 0.5f) * 16f, true);
		}

		public static bool Hides(int i, int j) => active.Count > 0 && active.TryGetValue(new Point(i, j), out var a) && !a.Settling;

		static void Begin(SpriteBatch sb, Effect effect) => sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);

		public override void PostDrawTiles()
		{
			if (active.Count == 0)
				return;
			float step = FrameTime.Game * 60f;
			var sb = Main.spriteBatch;
			var finished = new List<Point>();
			foreach (var (p, a) in active)
			{
				a.Tick += step;
				if (!Animatable(p.X, p.Y) || a.Tick >= a.Anim.Length + TailTicks)
				{
					finished.Add(p);
					continue;
				}
				if (!a.Settling && a.Tick >= a.Anim.Length)
				{
					a.Settling = true;
					Main.renderNow = true;
				}
				var t = Main.tile[p.X, p.Y];
				var tex = Main.instance.TilesRenderer.GetTileDrawTexture(t, p.X, p.Y);
				if (tex == null)
					continue;
				var corner = p.ToWorldCoordinates(0f, 0f) - Main.screenPosition;
				var light = Lighting.GetColor(p.X, p.Y);
				var parts = Pieces(t);
				bool full = parts.Count == 1 && parts[0].src.Height == 16;
				var pose = a.Settling ? Pose.Identity : a.Anim.Sample(a.Tick).Scaled(JuicyConfig.Strength);
				var pivot = a.Anim.Pivot;
				if (a.Mirror)
				{
					pose = pose.Mirrored;
					pivot.X = 16f - pivot.X;
				}
				var pos = corner + pivot + pose.Offset;
				var color = light * pose.Alpha;
				if (!a.Settling)
				{
					Begin(sb, null);
					var under = a.Separate ? light.MultiplyRGB(new Color(110, 110, 110)) : light;
					foreach (var (src, at) in parts)
						sb.Draw(tex, corner + at, src, under, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
					sb.End();
				}
				Begin(sb, pose.Flash > 0.001f ? FlashShader.Get(pose.Flash, Color.White) : null);
				foreach (var (src, at) in parts)
					sb.Draw(tex, pos, src, color, pose.Rotation, pivot - at, pose.Scale, SpriteEffects.None, 0f);
				if (full)
				{
					var center = pos + ((new Vector2(8f) - pivot) * pose.Scale).RotatedBy(pose.Rotation);
					DrawCrack(sb, p, center, pose.Rotation, pose.Scale, color);
				}
				sb.End();
			}
			foreach (var p in finished)
				active.Remove(p);
		}


		static void DrawCrack(SpriteBatch sb, Point p, Vector2 center, float rotation, Vector2 scale, Color color)
		{
			var hit = Main.LocalPlayer?.hitTile;
			if (hit?.data == null)
				return;
			foreach (var d in hit.data)
			{
				if (d == null || d.type != 1 || d.X != p.X || d.Y != p.Y || d.damage < 20)
					continue;
				int frame = d.damage >= 80 ? 3 : d.damage >= 60 ? 2 : d.damage >= 40 ? 1 : 0;
				var src = new Rectangle(d.crackStyle * 18, frame * 18, 16, 16);
				sb.Draw(TextureAssets.TileCrack.Value, center, src, color, rotation, new Vector2(8f), scale, SpriteEffects.None, 0f);
				return;
			}
		}
	}

	public class BlockHooks : GlobalTile
	{
		public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) => !BlockAnimation.Hides(i, j) && !FurnitureAnimation.Hides(i, j);

		public override void PlaceInWorld(int i, int j, int type, Item item)
		{
			BlockAnimation.PlayPlace(i, j);
			FurnitureAnimation.Play(i, j);
		}
	}
}
