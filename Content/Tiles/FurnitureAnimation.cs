using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace JuicyMod.Content.Tiles
{
	public class FurnitureAnimation : ModSystem
	{
		const int TailTicks = 6;

		class Placed
		{
			public Rectangle Area;
			public int Type;
			public JuicyAnimation Anim;
			public float Tick;
			public bool Settling;
		}

		static readonly List<Placed> placed = new();
		static readonly List<Point> remote = new();
		static List<JuicyAnimation> set;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.FurniturePlaceAnimation ?? true);

		public override void Load()
		{
			if (!Main.dedServ)
				set = JuicyAnimationSet.Load(Mod, "Assets/Animations/block_place.json");
		}

		public override void Unload()
		{
			placed.Clear();
			set = null;
		}

		public override void OnWorldUnload()
		{
			placed.Clear();
			remote.Clear();
		}

		public override bool HijackGetData(ref byte messageType, ref System.IO.BinaryReader reader, int playerNumber)
		{
			if (messageType != MessageID.PlaceObject || Main.netMode != NetmodeID.MultiplayerClient || !Enabled)
				return false;
			var stream = reader.BaseStream;
			long at = stream.Position;
			if (stream.Length - at >= 4)
			{
				remote.Add(new Point(reader.ReadInt16(), reader.ReadInt16()));
				stream.Position = at;
			}
			return false;
		}

		public override void PostUpdateEverything()
		{
			if (remote.Count == 0)
				return;
			foreach (var p in remote)
				if (Main.LocalPlayer.Distance(new Vector2(p.X, p.Y) * 16f) < 2000f)
					Play(p.X, p.Y);
			remote.Clear();
		}

		public static bool Handles(int i, int j)
		{
			if (!WorldGen.InWorld(i, j))
				return false;
			var t = Main.tile[i, j];
			return t.HasTile && Main.tileFrameImportant[t.TileType] && !TileID.Sets.Platforms[t.TileType] && TileObjectData.GetTileData(t) != null;
		}

		public static void Play(int i, int j)
		{
			if (Main.dedServ || !Enabled || set == null || set.Count == 0 || !Handles(i, j))
				return;
			var t = Main.tile[i, j];
			var data = TileObjectData.GetTileData(t);
			var origin = TileObjectData.TopLeft(i, j);
			var area = new Rectangle(origin.X, origin.Y, System.Math.Max(1, data.Width), System.Math.Max(1, data.Height));
			placed.RemoveAll(p => p.Area.Intersects(area));
			placed.Add(new Placed { Area = area, Type = t.TileType, Anim = set[Main.rand.Next(set.Count)] });
			Main.renderNow = true;
		}

		public static bool Hides(int i, int j)
		{
			if (placed.Count == 0)
				return false;
			foreach (var p in placed)
				if (!p.Settling && p.Area.Contains(i, j))
					return true;
			return false;
		}

		static bool Intact(Placed p)
		{
			for (int x = p.Area.Left; x < p.Area.Right; x++)
				for (int y = p.Area.Top; y < p.Area.Bottom; y++)
					if (!WorldGen.InWorld(x, y) || !Main.tile[x, y].HasTile || Main.tile[x, y].TileType != p.Type)
						return false;
			return true;
		}

		public override void PostDrawTiles()
		{
			if (placed.Count == 0)
				return;
			float step = FrameTime.Game * 60f;
			var sb = Main.spriteBatch;
			for (int n = placed.Count - 1; n >= 0; n--)
			{
				var p = placed[n];
				p.Tick += step;
				if (!Intact(p) || p.Tick >= p.Anim.Length + TailTicks)
				{
					placed.RemoveAt(n);
					if (!p.Settling)
						Main.renderNow = true;
					continue;
				}
				if (!p.Settling && p.Tick >= p.Anim.Length)
				{
					p.Settling = true;
					Main.renderNow = true;
				}
				var pose = p.Settling ? Pose.Identity : p.Anim.Sample(p.Tick).Scaled(JuicyConfig.Strength);
				var pivot = new Vector2((p.Area.X + p.Area.Width * 0.5f) * 16f, p.Area.Bottom * 16f) - Main.screenPosition;
				var local = Matrix.CreateTranslation(-pivot.X, -pivot.Y, 0f) * Matrix.CreateScale(pose.Scale.X, pose.Scale.Y, 1f) * Matrix.CreateRotationZ(pose.Rotation)
					* Matrix.CreateTranslation(pivot.X + pose.Offset.X, pivot.Y + pose.Offset.Y, 0f);
				var effect = pose.Flash > 0.001f ? FlashShader.Get(pose.Flash, Color.White) : null;
				sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, effect, local * Main.GameViewMatrix.TransformationMatrix);
				DrawObject(sb, p, pose.Alpha);
				sb.End();
			}
		}

		static void DrawObject(SpriteBatch sb, Placed p, float alpha)
		{
			for (int x = p.Area.Left; x < p.Area.Right; x++)
				for (int y = p.Area.Top; y < p.Area.Bottom; y++)
				{
					var t = Main.tile[x, y];
					var tex = Main.instance.TilesRenderer.GetTileDrawTexture(t, x, y);
					if (tex == null)
						continue;
					var data = TileObjectData.GetTileData(t);
					int row = y - p.Area.Top;
					int height = data?.CoordinateHeights != null && row < data.CoordinateHeights.Length ? data.CoordinateHeights[row] : 16;
					int offsetY = data?.DrawYOffset ?? 0;
					var at = new Vector2(x * 16f, y * 16f + offsetY) - Main.screenPosition;
					sb.Draw(tex, at, new Rectangle(t.TileFrameX, t.TileFrameY, 16, height), Lighting.GetColor(x, y) * alpha);
				}
		}
	}
}
