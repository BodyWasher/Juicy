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
	public class DoorAnimation : ModSystem
	{
		const int TailTicks = 8;

		class Active
		{
			public bool Open;
			public bool Left;
			public float Tick;
			public bool Settling;
		}

		static readonly Dictionary<Point, Active> active = new();
		static JuicyAnimation openAnim, closeAnim;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			openAnim = JuicyAnimation.Load(Mod, "Assets/Animations/door_open.json");
			closeAnim = Mod.FileExists("Assets/Animations/door_close.json") ? JuicyAnimation.Load(Mod, "Assets/Animations/door_close.json") : null;
			On_WorldGen.OpenDoor += OpenDoor;
			On_WorldGen.CloseDoor += CloseDoor;
		}

		public override void Unload()
		{
			active.Clear();
			openAnim = closeAnim = null;
		}

		public override void OnWorldUnload() => active.Clear();

		static bool Enabled => !Main.dedServ && JuicyConfig.On && (JuicyConfig.Instance?.DoorAnimation ?? true);

		static bool OpenDoor(On_WorldGen.orig_OpenDoor orig, int i, int j, int direction)
		{
			bool done = orig(i, j, direction);
			if (done && Enabled)
				for (int x = i - 1; x <= i + 1; x++)
					if (TryOpenOrigin(x, j, out var origin, out bool left))
					{
						Start(origin, true, left);
						break;
					}
			return done;
		}

		static bool CloseDoor(On_WorldGen.orig_CloseDoor orig, int i, int j, bool forced)
		{
			bool wasLeft = false;
			for (int x = i - 1; x <= i + 1; x++)
				if (TryOpenOrigin(x, j, out _, out bool l))
				{
					wasLeft = l;
					break;
				}
			bool done = orig(i, j, forced);
			if (done && Enabled)
				for (int x = i - 1; x <= i + 1; x++)
					if (TryClosedOrigin(x, j, out var origin))
					{
						Start(origin, false, wasLeft);
						break;
					}
			return done;
		}

		static void Start(Point origin, bool open, bool left)
		{
			foreach (var key in new List<Point>(active.Keys))
				if (System.Math.Abs(key.X - origin.X) <= 2 && System.Math.Abs(key.Y - origin.Y) <= 2)
					active.Remove(key);
			active[origin] = new Active { Open = open, Left = left };
			Main.renderNow = true;
		}

		static bool TryOpenOrigin(int x, int y, out Point origin, out bool left)
		{
			origin = default;
			left = false;
			if (!WorldGen.InWorld(x, y))
				return false;
			var t = Main.tile[x, y];
			if (!t.HasTile || t.TileType != TileID.OpenDoor)
				return false;
			int col = t.TileFrameX % 72 / 18;
			left = col >= 2;
			origin = new Point(x - col % 2, y - t.TileFrameY % 54 / 18);
			return true;
		}

		static bool TryClosedOrigin(int x, int y, out Point origin)
		{
			origin = default;
			if (!WorldGen.InWorld(x, y))
				return false;
			var t = Main.tile[x, y];
			if (!t.HasTile || t.TileType != TileID.ClosedDoor)
				return false;
			origin = new Point(x, y - t.TileFrameY % 54 / 18);
			return true;
		}

		public static bool Hides(int i, int j, int type)
		{
			if (active.Count == 0)
				return false;
			if (type == TileID.OpenDoor)
				return TryOpenOrigin(i, j, out var o, out _) && active.TryGetValue(o, out var a) && a.Open && !a.Settling;
			if (type == TileID.ClosedDoor)
				return TryClosedOrigin(i, j, out var c) && active.TryGetValue(c, out var b) && !b.Open && !b.Settling;
			return false;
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
				var anim = a.Open || closeAnim == null ? openAnim : closeAnim;
				bool valid = a.Open ? TryOpenOrigin(origin.X, origin.Y, out var o, out _) && o == origin : TryClosedOrigin(origin.X, origin.Y, out var c) && c == origin;
				if (!valid || a.Tick >= anim.Length + TailTicks)
				{
					finished.Add(origin);
					continue;
				}
				if (!a.Settling && a.Tick >= anim.Length)
				{
					a.Settling = true;
					Main.renderNow = true;
				}
				var pose = a.Settling ? Pose.Identity : anim.Sample(a.Tick).Scaled(JuicyConfig.Strength);
				int width = a.Open ? 2 : 1;
				var pivot = anim.Pivot;
				bool reused = !a.Open && closeAnim == null;
				if (reused)
				{
					pivot.X *= 0.5f;
					pose = pose with { Offset = new Vector2(pose.Offset.X * 0.5f, pose.Offset.Y) };
				}
				if (a.Left != reused)
				{
					pose = pose.Mirrored;
					pivot.X = width * 16 - pivot.X;
				}
				var effect = pose.Flash > 0.001f ? FlashShader.Get(pose.Flash, Color.White) : null;
				sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);
				DrawDoor(sb, origin, width, pose, pivot);
				sb.End();
			}
			foreach (var p in finished)
				active.Remove(p);
		}

		static void DrawDoor(SpriteBatch sb, Point origin, int width, Pose pose, Vector2 pivot)
		{
			var texOwner = Main.tile[origin.X, origin.Y].TileType;
			Main.instance.LoadTiles(texOwner);
			var tex = TextureAssets.Tile[texOwner].Value;
			var basePos = origin.ToWorldCoordinates(0f, 0f) - Main.screenPosition + pivot;
			for (int dx = 0; dx < width; dx++)
				for (int dy = 0; dy < 3; dy++)
				{
					int x = origin.X + dx, y = origin.Y + dy;
					var t = Main.tile[x, y];
					if (!t.HasTile)
						continue;
					var src = new Rectangle(t.TileFrameX, t.TileFrameY, 16, 16);
					var local = new Vector2(dx * 16, dy * 16) - pivot;
					var pos = basePos + pose.Offset + (local * pose.Scale).RotatedBy(pose.Rotation);
					var color = Lighting.GetColor(x, y) * pose.Alpha;
					sb.Draw(tex, pos, src, color, pose.Rotation, Vector2.Zero, pose.Scale, SpriteEffects.None, 0f);
				}
		}
	}

	public class DoorHide : GlobalTile
	{
		public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) => !DoorAnimation.Hides(i, j, type);
	}
}
