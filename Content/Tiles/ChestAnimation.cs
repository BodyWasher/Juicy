using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class ChestAnimation : ModSystem
	{
		const int TailTicks = 8;

		class Active
		{
			public JuicyAnimation Anim;
			public float Tick;
			public bool Settling;
		}

		static readonly Dictionary<Point, Active> active = new();
		static readonly HashSet<int> open = new();
		static readonly HashSet<int> nowOpen = new();
		static JuicyAnimation openAnim, closeAnim;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var set = JuicyAnimationSet.Load(Mod, "Assets/Animations/chest.json");
			openAnim = set[0];
			closeAnim = set.Count > 1 ? set[1] : set[0];
		}

		public override void Unload()
		{
			active.Clear();
			open.Clear();
			openAnim = closeAnim = null;
		}

		public override void OnWorldUnload()
		{
			active.Clear();
			open.Clear();
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.ChestAnimation ?? true);

		public override void PostUpdateEverything()
		{
			if (Main.dedServ)
				return;
			nowOpen.Clear();
			foreach (var p in Main.player)
				if (p.active && p.chest >= 0 && p.chest < Main.maxChests && Main.chest[p.chest] != null)
					nowOpen.Add(p.chest);
			if (Enabled)
			{
				foreach (int c in nowOpen)
					if (!open.Contains(c))
						Start(c, openAnim);
				foreach (int c in open)
					if (!nowOpen.Contains(c))
						Start(c, closeAnim);
			}
			open.Clear();
			open.UnionWith(nowOpen);
		}

		static void Start(int index, JuicyAnimation anim)
		{
			var chest = Main.chest[index];
			if (chest == null || anim == null || !IsChest(chest.x, chest.y))
				return;
			active[new Point(chest.x, chest.y)] = new Active { Anim = anim };
			Main.renderNow = true;
		}

		static bool IsChest(int x, int y)
		{
			if (!WorldGen.InWorld(x, y))
				return false;
			var t = Main.tile[x, y];
			return t.HasTile && TileID.Sets.BasicChest[t.TileType];
		}

		static Point Origin(int i, int j)
		{
			var t = Main.tile[i, j];
			return new Point(i - t.TileFrameX % 36 / 18, j - t.TileFrameY % 38 / 18);
		}

		public static bool Hides(int i, int j, int type)
		{
			if (active.Count == 0 || !TileID.Sets.BasicChest[type])
				return false;
			return active.TryGetValue(Origin(i, j), out var a) && !a.Settling;
		}

		public override void PostDrawTiles()
		{
			if (active.Count == 0)
				return;
			float step = FrameTime.Game * 60f;
			var sb = Main.spriteBatch;
			var finished = new List<Point>();
			foreach (var (origin, a) in active)
			{
				a.Tick += step;
				if (!IsChest(origin.X, origin.Y) || a.Tick >= a.Anim.Length + TailTicks)
				{
					finished.Add(origin);
					continue;
				}
				if (!a.Settling && a.Tick >= a.Anim.Length)
				{
					a.Settling = true;
					Main.renderNow = true;
				}
				if (a.Settling)
					continue;
				var pose = a.Anim.Sample(a.Tick).Scaled(JuicyConfig.Strength);
				var effect = pose.Flash > 0.001f ? FlashShader.Get(pose.Flash, Color.White) : null;
				sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);
				DrawChest(sb, origin, pose, a.Anim.Pivot);
				sb.End();
			}
			foreach (var p in finished)
				active.Remove(p);
		}

		static void DrawChest(SpriteBatch sb, Point origin, Pose pose, Vector2 pivot)
		{
			int frame = System.Math.Clamp(pose.Frame, 0, 2);
			var basePos = origin.ToWorldCoordinates(0f, 0f) - Main.screenPosition + pivot;
			for (int dx = 0; dx < 2; dx++)
				for (int dy = 0; dy < 2; dy++)
				{
					int x = origin.X + dx, y = origin.Y + dy;
					var t = Main.tile[x, y];
					if (!t.HasTile)
						continue;
					var tex = Main.instance.TilesRenderer.GetTileDrawTexture(t, x, y);
					if (tex == null)
						continue;
					var src = new Rectangle(t.TileFrameX, t.TileFrameY % 38 + frame * 38, 16, 16);
					var local = new Vector2(dx * 16, dy * 16) - pivot;
					var pos = basePos + pose.Offset + (local * pose.Scale).RotatedBy(pose.Rotation);
					sb.Draw(tex, pos, src, Lighting.GetColor(x, y) * pose.Alpha, pose.Rotation, Vector2.Zero, pose.Scale, SpriteEffects.None, 0f);
				}
		}
	}

	public class ChestHide : GlobalTile
	{
		public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) => !ChestAnimation.Hides(i, j, type);
	}
}
