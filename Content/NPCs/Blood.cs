using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.NPCs
{
	public enum BloodKind
	{
		None,
		Blood,
		Sparks
	}

	public readonly record struct BloodStyle(BloodKind Kind, Color Color);

	public static class BloodTypes
	{
		static readonly Color Red = new(150, 12, 22);
		static readonly Color SlimeBlue = new(40, 90, 230);
		static readonly Color Bone = new(170, 168, 158);
		static readonly Color Alien = new(70, 210, 70);
		static readonly Color Crystal = new(150, 220, 255);
		static readonly Color Spark = new(255, 190, 80);

		static bool Sound(NPC npc, SoundStyle style) => npc.HitSound.HasValue && npc.HitSound.Value.SoundPath == style.SoundPath;

		public static BloodStyle Of(NPC npc)
		{
			if (npc.type == NPCID.TargetDummy)
				return new(BloodKind.None, Color.Transparent);
			if (npc.aiStyle == NPCAIStyleID.Slime || npc.type == NPCID.KingSlime || npc.type == NPCID.QueenSlimeBoss)
				return new(BloodKind.Blood, npc.color.A > 0 && npc.color != Color.Black ? new Color(npc.color.R, npc.color.G, npc.color.B) : SlimeBlue);
			if (NPCID.Sets.BelongsToInvasionMartianMadness[npc.type])
				return new(BloodKind.Blood, Alien);
			if (Sound(npc, SoundID.NPCHit4))
				return new(BloodKind.Sparks, Spark);
			if (Sound(npc, SoundID.NPCHit2))
				return new(BloodKind.Blood, Bone);
			if (Sound(npc, SoundID.NPCHit5))
				return new(BloodKind.Blood, Crystal);
			if (Sound(npc, SoundID.NPCHit36) || Sound(npc, SoundID.NPCHit54) || Sound(npc, SoundID.NPCHit3))
				return new(BloodKind.None, Color.Transparent);
			return new(BloodKind.Blood, Red);
		}
	}

	public class Blood : ModSystem
	{
		const int MaxDrops = 600;
		const int MaxStains = 500;
		const float StainLife = 20f * 60f;
		const float StainFade = 4f * 60f;

		class Drop
		{
			public Vector2 Position, Velocity;
			public Color Color;
			public float Age, Life, Size;
			public bool Spark, NoStain;
		}

		class Stain
		{
			public Vector2 Position;
			public Color Color;
			public float Age;
			public int Size;
		}

		static readonly List<Drop> drops = new();
		static readonly List<Stain> stains = new();

		public static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.Blood ?? true);
		static bool Stains => JuicyConfig.Instance?.BloodStains ?? true;

		public override void Unload()
		{
			drops.Clear();
			stains.Clear();
		}

		public override void OnWorldUnload()
		{
			drops.Clear();
			stains.Clear();
		}

		public static void Spray(Vector2 origin, Vector2 area, BloodStyle style, int count, int direction, float speed)
		{
			if (Main.dedServ || !Enabled || style.Kind == BloodKind.None || count <= 0)
				return;
			bool spark = style.Kind == BloodKind.Sparks;
			for (int i = 0; i < count; i++)
			{
				if (drops.Count >= MaxDrops)
					drops.RemoveAt(0);
				var dir = new Vector2(direction == 0 ? Main.rand.NextFloat(-1f, 1f) : direction * Main.rand.NextFloat(0.3f, 1f), Main.rand.NextFloat(-1.2f, 0.2f));
				var shade = Main.rand.NextFloat(0.75f, 1.1f);
				drops.Add(new Drop
				{
					Position = origin + new Vector2(Main.rand.NextFloat(-0.5f, 0.5f) * area.X, Main.rand.NextFloat(-0.5f, 0.5f) * area.Y),
					Velocity = dir * speed * Main.rand.NextFloat(0.4f, 1.2f),
					Color = new Color((int)(style.Color.R * shade), (int)(style.Color.G * shade), (int)(style.Color.B * shade)),
					Life = spark ? Main.rand.NextFloat(12f, 22f) : Main.rand.NextFloat(50f, 90f),
					Size = spark ? 1f : Main.rand.Next(1, 3),
					Spark = spark,
				});
			}
		}

		static void Add(Drop d)
		{
			if (drops.Count >= MaxDrops)
				drops.RemoveAt(0);
			drops.Add(d);
		}

		public static void Sparks(Vector2 origin, Vector2 direction, int count, float speed)
		{
			if (Main.dedServ || count <= 0)
				return;
			direction = direction == Vector2.Zero ? new Vector2(0f, -1f) : Vector2.Normalize(direction);
			for (int i = 0; i < count; i++)
			{
				var dir = direction.RotatedBy(Main.rand.NextFloat(-0.9f, 0.9f));
				float shade = Main.rand.NextFloat(0.8f, 1.1f);
				Add(new Drop
				{
					Position = origin,
					Velocity = dir * speed * Main.rand.NextFloat(0.5f, 1.2f),
					Color = new Color((int)(255 * shade), (int)(190 * shade), (int)(80 * shade)),
					Life = Main.rand.NextFloat(8f, 16f),
					Size = 1f,
					Spark = true,
				});
			}
		}

		public static void Splash(Vector2 origin, float width, Color color, int count, float speed)
		{
			if (Main.dedServ || count <= 0)
				return;
			for (int i = 0; i < count; i++)
			{
				float shade = Main.rand.NextFloat(0.85f, 1.1f);
				Add(new Drop
				{
					Position = origin + new Vector2(Main.rand.NextFloat(-0.5f, 0.5f) * width, -2f),
					Velocity = new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), -speed * Main.rand.NextFloat(0.45f, 1.1f)),
					Color = new Color((int)(color.R * shade), (int)(color.G * shade), (int)(color.B * shade)),
					Life = Main.rand.NextFloat(40f, 70f),
					Size = Main.rand.Next(1, 3),
					NoStain = true,
				});
			}
		}

		public static void Trail(Vector2 position, BloodStyle style)
		{
			if (style.Kind == BloodKind.Blood && Main.rand.NextBool(3))
				Spray(position, Vector2.Zero, style, 1, 0, 0.6f);
		}

		static bool Platform(int x, int y)
		{
			if (!WorldGen.InWorld(x, y))
				return false;
			var t = Main.tile[x, y];
			return t.HasTile && !t.IsActuated && Main.tileSolidTop[t.TileType] && !Main.tileSolid[t.TileType];
		}

		static void AddStain(Vector2 pos, Color color, int size)
		{
			if (!Stains)
				return;
			if (stains.Count >= MaxStains)
				stains.RemoveAt(0);
			stains.Add(new Stain { Position = new Vector2((int)pos.X, (int)pos.Y), Color = color * 0.9f, Size = size });
		}

		public override void PostUpdateDusts()
		{
			if (Main.dedServ)
				return;
			for (int i = drops.Count - 1; i >= 0; i--)
			{
				var d = drops[i];
				d.Age++;
				if (d.Age >= d.Life)
				{
					drops.RemoveAt(i);
					continue;
				}
				d.Velocity.Y = System.Math.Min(d.Velocity.Y + (d.Spark ? 0.12f : 0.22f), 9f);
				d.Velocity.X *= 0.99f;
				var next = d.Position + d.Velocity;
				var tile = next.ToTileCoordinates();
				if (WorldGen.InWorld(tile.X, tile.Y) && WorldGen.SolidOrSlopedTile(tile.X, tile.Y))
				{
					if (!d.Spark)
						if (!d.NoStain)
							AddStain(next, d.Color, (int)d.Size + Main.rand.Next(0, 2));
					drops.RemoveAt(i);
					continue;
				}
				if (d.Velocity.Y > 0f && Platform(tile.X, tile.Y) && d.Position.Y <= tile.Y * 16 + 1f)
				{
					if (!d.Spark && !d.NoStain)
						AddStain(new Vector2(next.X, tile.Y * 16), d.Color, (int)d.Size + Main.rand.Next(0, 2));
					drops.RemoveAt(i);
					continue;
				}
				if (Collision.WetCollision(next, 1, 1))
				{
					drops.RemoveAt(i);
					continue;
				}
				d.Position = next;
			}
			for (int i = stains.Count - 1; i >= 0; i--)
			{
				var s = stains[i];
				s.Age++;
				var tile = (s.Position + new Vector2(0.5f)).ToTileCoordinates();
				bool supported = false;
				for (int dx = -1; dx <= 1 && !supported; dx++)
					for (int dy = -1; dy <= 1 && !supported; dy++)
						supported = WorldGen.InWorld(tile.X + dx, tile.Y + dy) && (WorldGen.SolidOrSlopedTile(tile.X + dx, tile.Y + dy) || Platform(tile.X + dx, tile.Y + dy));
				if (s.Age >= StainLife || !supported)
					stains.RemoveAt(i);
			}
		}

		public override void PostDrawTiles()
		{
			if (stains.Count == 0 && drops.Count == 0)
				return;
			var sb = Main.spriteBatch;
			var px = TextureAssets.MagicPixel.Value;
			var src = new Rectangle(0, 0, 1, 1);
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			foreach (var s in stains)
			{
				float fade = s.Age > StainLife - StainFade ? (StainLife - s.Age) / StainFade : 1f;
				var light = Lighting.GetColor((int)(s.Position.X / 16f), (int)(s.Position.Y / 16f));
				sb.Draw(px, s.Position - Main.screenPosition, src, s.Color.MultiplyRGB(light) * fade, 0f, Vector2.Zero, s.Size, SpriteEffects.None, 0f);
			}
			foreach (var d in drops)
			{
				var light = d.Spark ? Color.White : Lighting.GetColor((int)(d.Position.X / 16f), (int)(d.Position.Y / 16f));
				float alpha = d.Spark ? 1f - d.Age / d.Life : 1f;
				var size = new Vector2(d.Size, d.Size + (System.Math.Abs(d.Velocity.Y) > 3f ? 1f : 0f));
				sb.Draw(px, (d.Position - Main.screenPosition).Floor(), src, d.Color.MultiplyRGB(light) * alpha, 0f, Vector2.Zero, size, SpriteEffects.None, 0f);
			}
			sb.End();
		}
	}
}
