using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.NPCs
{
	public class Gibs : ModSystem
	{
		const int PieceSize = 12;
		const int MaxSide = 4;
		const int BigPiece = 20;
		const int BigMaxSide = 10;
		const float ShatterArea = 90f * 90f;
		const float RestTicks = 8f * 60f;
		const float FadeTicks = 60f;
		const float QuickFade = 20f;

		class Piece
		{
			public Texture2D Texture;
			public Rectangle Source;
			public Vector2 Position, Velocity;
			public float Rotation, Spin, Scale, Age, Rest, Fade;
			public SpriteEffects Effects;
			public Color Tint, Overlay;
			public BloodStyle Blood;
			public double Born;
			public bool Dying, Settled, Plain, Owned, Big;
			public int Slow;
		}

		readonly struct PendingKill
		{
			public readonly NPC Npc;
			public readonly BloodStyle Style;
			public readonly int Dir, Depth;
			public readonly float Ratio;
			public readonly bool Gibs;
			public readonly NPC.HitInfo Hit;

			public PendingKill(NPC npc, BloodStyle style, int dir, float ratio, bool gibs, int depth, NPC.HitInfo hit)
			{
				Npc = npc;
				Style = style;
				Dir = dir;
				Ratio = ratio;
				Gibs = gibs;
				Depth = depth;
				Hit = hit;
			}
		}

		static readonly List<Piece> pieces = new();
		static readonly Stack<PendingKill> pending = new();
		static bool suppressGore;
		static int strikeDepth;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.Gibs ?? true);
		static int Limit => JuicyConfig.Instance?.GibLimit ?? 360;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			On_NPC.StrikeNPC_HitInfo_bool_bool += StrikeNPC;
			On_NPC.HitEffect_HitInfo += HitEffect;
			On_Gore.NewGore_IEntitySource_Vector2_Vector2_int_float += NewGore;
			On_Main.DrawNPCs += DrawNPCs;
		}

		public override void Unload() => Clear();

		public override void OnWorldUnload() => Clear();

		static void Clear()
		{
			foreach (var p in pieces)
				Drop(p);
			pieces.Clear();
			pending.Clear();
			strikeDepth = 0;
		}

		static void Drop(Piece p)
		{
			if (!p.Owned || p.Texture == null)
				return;
			var t = p.Texture;
			p.Texture = null;
			Main.QueueMainThreadAction(t.Dispose);
		}

		static int NewGore(On_Gore.orig_NewGore_IEntitySource_Vector2_Vector2_int_float orig, IEntitySource source, Vector2 position, Vector2 velocity, int type, float scale)
		{
			if (suppressGore)
				return Main.maxGore;
			return orig(source, position, velocity, type, scale);
		}

		static int StrikeNPC(On_NPC.orig_StrikeNPC_HitInfo_bool_bool orig, NPC self, NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction)
		{
			int depth = ++strikeDepth;
			try
			{
				return orig(self, hit, fromNet, noPlayerInteraction);
			}
			finally
			{
				strikeDepth--;
				while (pending.Count > 0 && pending.Peek().Depth == depth)
				{
					var p = pending.Pop();
					var root = p.Npc.realLife >= 0 && p.Npc.realLife < Main.maxNPCs ? Main.npc[p.Npc.realLife] : p.Npc;
					if (!p.Npc.active || !root.active)
						FinishKill(p.Npc, p.Style, p.Dir, p.Ratio, p.Gibs);
					else
					{
						KillGhosts.Forget(p.Npc);
						if (p.Npc.TryGetGlobalNPC(out HitFlashNPC flash))
							flash.ApplyHit(p.Npc, p.Hit);
					}
				}
			}
		}

		static void HitEffect(On_NPC.orig_HitEffect_HitInfo orig, NPC self, NPC.HitInfo hit)
		{
			bool killing = self.life <= 0;
			var style = BloodTypes.Of(self);
			bool gibs = killing && Enabled && JuicyConfig.On && style.Kind != BloodKind.None && CanGib(self);
			suppressGore = gibs;
			try
			{
				orig(self, hit);
			}
			finally
			{
				suppressGore = false;
			}
			if (Main.dedServ || !JuicyConfig.On)
				return;
			float before = System.Math.Max(1, self.life + hit.Damage);
			float ratio = MathHelper.Clamp(hit.Damage / before, 0f, 1f);
			float strength = JuicyConfig.Strength;
			int dir = hit.HitDirection;
			var side = self.Center - new Vector2(dir * self.width * 0.25f, 0f);
			Blood.Spray(side, new Vector2(self.width * 0.3f, self.height * 0.5f), style, (int)((2f + ratio * 30f) * strength), dir, 2f + ratio * 4f);
			if (!killing)
				return;
			if (strikeDepth > 0)
				pending.Push(new PendingKill(self, style, dir, ratio, gibs, strikeDepth, hit));
			else
				FinishKill(self, style, dir, ratio, gibs);
		}

		static void FinishKill(NPC self, BloodStyle style, int dir, float ratio, bool gibs)
		{
			float strength = JuicyConfig.Strength;
			Blood.Spray(self.Center, new Vector2(self.width * 0.6f, self.height * 0.6f), style, (int)((15f + ratio * 25f) * strength), 0, 3f + ratio * 3f);
			if (gibs)
			{
				Slice(self, style, dir, ratio);
				if (self.boss)
					KillGhosts.Forget(self);
			}
		}

		public static void Spawn(Texture2D texture, Vector2 position, Vector2 velocity, float spin, SpriteEffects effects)
		{
			if (texture != null)
				Spawn(texture, texture.Bounds, position, velocity, spin, effects);
		}

		public static void Spawn(Texture2D texture, Rectangle source, Vector2 position, Vector2 velocity, float spin, SpriteEffects effects)
		{
			if (Main.dedServ || texture == null)
				return;
			pieces.Add(new Piece
			{
				Texture = texture,
				Source = source,
				Position = position,
				Velocity = velocity,
				Spin = spin,
				Scale = 1f,
				Effects = effects,
				Tint = Color.White,
				Born = double.NegativeInfinity,
				Plain = true,
			});
			Trim();
		}

		static bool CanGib(NPC npc)
		{
			if (npc.hide || npc.alpha >= 250 || NPCID.Sets.ProjectileNPC[npc.type] || npc.frame.Width <= 0 || npc.frame.Height <= 0)
				return false;
			return true;
		}

		static bool IsSlime(NPC npc) => npc.aiStyle == NPCAIStyleID.Slime || npc.type == NPCID.KingSlime || npc.type == NPCID.QueenSlimeBoss;

		static void Slice(NPC npc, BloodStyle style, int dir, float ratio)
		{
			Main.instance.LoadNPC(npc.type);
			var tex = TextureAssets.Npc[npc.type].Value;
			if (tex == null)
				return;
			var frame = Rectangle.Intersect(npc.frame, tex.Bounds);
			if (frame.Width <= 0 || frame.Height <= 0)
				return;
			var data = new Color[frame.Width * frame.Height];
			tex.GetData(0, frame, data, 0, data.Length);
			int cols = Side(frame.Width * npc.scale);
			int rows = Side(frame.Height * npc.scale);
			var fx = npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
			var tint = npc.GetAlpha(Color.White);
			var overlay = npc.color;
			var frameCenter = new Vector2(frame.Width, frame.Height) * 0.5f;
			var drawCenter = npc.Bottom + new Vector2(0f, npc.gfxOffY + 4f - frame.Height * npc.scale * 0.5f);
			double now = FrameTime.GameClock;
			float speed = 1.4f + ratio * 1.8f;
			bool big = cols * rows > MaxSide * MaxSide && frame.Width * frame.Height * npc.scale * npc.scale > ShatterArea;
			if (IsSlime(npc) || big)
			{
				var generated = IsSlime(npc)
					? SlimeClouds(data, frame.Width, frame.Height)
					: Shatter(data, frame.Width, frame.Height, BigPiece / System.Math.Max(0.25f, npc.scale));
				foreach (var (piece, local) in generated)
				{
					var at = local;
					if (fx == SpriteEffects.FlipHorizontally)
						at.X = -at.X;
					at *= npc.scale;
					var outward = at == Vector2.Zero ? new Vector2(0f, -1f) : Vector2.Normalize(at);
					pieces.Add(new Piece
					{
						Texture = piece,
						Source = piece.Bounds,
						Position = drawCenter + at,
						Velocity = (outward * 0.6f + new Vector2(dir * 0.5f, -1f)) * speed * Main.rand.NextFloat(0.6f, 1.1f) + npc.velocity * 0.2f,
						Spin = Main.rand.NextFloat(-0.25f, 0.25f) + dir * 0.08f,
						Scale = npc.scale,
						Effects = fx,
						Tint = tint,
						Overlay = overlay,
						Blood = style,
						Born = now,
						Owned = true,
						Big = big,
					});
				}
				Trim();
				return;
			}
			for (int cx = 0; cx < cols; cx++)
				for (int cy = 0; cy < rows; cy++)
				{
					int x0 = frame.Width * cx / cols, x1 = frame.Width * (cx + 1) / cols;
					int y0 = frame.Height * cy / rows, y1 = frame.Height * (cy + 1) / rows;
					if (!Opaque(data, frame.Width, x0, y0, x1, y1))
						continue;
					Tighten(data, frame.Width, ref x0, ref y0, ref x1, ref y1);
					var src = new Rectangle(frame.X + x0, frame.Y + y0, x1 - x0, y1 - y0);
					var local = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f) - frameCenter;
					if (fx == SpriteEffects.FlipHorizontally)
						local.X = -local.X;
					local *= npc.scale;
					var outward = local == Vector2.Zero ? new Vector2(0f, -1f) : Vector2.Normalize(local);
					var vel = (outward * 0.6f + new Vector2(dir * 0.5f, -1f)) * speed * Main.rand.NextFloat(0.6f, 1.1f) + npc.velocity * 0.2f;
					pieces.Add(new Piece
					{
						Texture = tex,
						Source = src,
						Position = drawCenter + local,
						Velocity = vel,
						Spin = Main.rand.NextFloat(-0.25f, 0.25f) + dir * 0.08f,
						Scale = npc.scale,
						Effects = fx,
						Tint = tint,
						Overlay = overlay,
						Blood = style,
						Born = now,
					});
				}
			Trim();
		}

		static IEnumerable<(Texture2D, Vector2)> SlimeClouds(Color[] data, int w, int h)
		{
			float cell = System.Math.Clamp(System.MathF.Sqrt(w * h) / 2.6f, 10f, 24f);
			int gw = System.Math.Max(1, (int)System.MathF.Ceiling(w / cell));
			int gh = System.Math.Max(1, (int)System.MathF.Ceiling(h / cell));
			int minPx = System.Math.Max(24, (int)(cell * cell * 0.22f));
			int minSide = System.Math.Max(6, (int)(cell * 0.5f));
			var center = new Vector2(w, h) * 0.5f;
			var puffs = new Vector3[5];
			var gd = Main.graphics.GraphicsDevice;
			for (int gy = 0; gy < gh; gy++)
				for (int gx = 0; gx < gw; gx++)
				{
					float cx = (gx + 0.5f + Main.rand.NextFloat(-0.35f, 0.35f)) * cell;
					float cy = (gy + 0.5f + Main.rand.NextFloat(-0.35f, 0.35f)) * cell;
					float r0 = cell * Main.rand.NextFloat(0.34f, 0.46f);
					int n = 1 + Main.rand.Next(2, 5);
					puffs[0] = new Vector3(cx, cy, r0);
					float fx0 = cx - r0, fx1 = cx + r0, fy0 = cy - r0, fy1 = cy + r0;
					for (int i = 1; i < n; i++)
					{
						float ang = Main.rand.NextFloat(MathHelper.TwoPi);
						float dist = r0 * Main.rand.NextFloat(0.45f, 0.85f);
						float pr = r0 * Main.rand.NextFloat(0.48f, 0.78f);
						float ux = cx + System.MathF.Cos(ang) * dist;
						float uy = cy + System.MathF.Sin(ang) * dist;
						puffs[i] = new Vector3(ux, uy, pr);
						if (ux - pr < fx0) fx0 = ux - pr;
						if (ux + pr > fx1) fx1 = ux + pr;
						if (uy - pr < fy0) fy0 = uy - pr;
						if (uy + pr > fy1) fy1 = uy + pr;
					}
					int rx0 = System.Math.Max(0, ((int)System.MathF.Floor(fx0)) & ~1);
					int ry0 = System.Math.Max(0, ((int)System.MathF.Floor(fy0)) & ~1);
					int rx1 = System.Math.Min(w, (int)System.MathF.Ceiling(fx1) + 1);
					int ry1 = System.Math.Min(h, (int)System.MathF.Ceiling(fy1) + 1);
					if (rx1 - rx0 < minSide || ry1 - ry0 < minSide)
						continue;
					int rw = rx1 - rx0, rh = ry1 - ry0;
					var mask = new bool[rw * rh];
					int count = 0;
					int minX = rx1, minY = ry1, maxX = rx0 - 1, maxY = ry0 - 1;
					for (int y = ry0; y < ry1; y += 2)
						for (int x = rx0; x < rx1; x += 2)
						{
							float sx = x + 1f, sy = y + 1f;
							bool hit = false;
							for (int i = 0; i < n; i++)
							{
								float dx = sx - puffs[i].X, dy = sy - puffs[i].Y;
								if (dx * dx + dy * dy <= puffs[i].Z * puffs[i].Z)
								{
									hit = true;
									break;
								}
							}
							if (!hit)
								continue;
							for (int dy = 0; dy < 2 && y + dy < ry1; dy++)
								for (int dx = 0; dx < 2 && x + dx < rx1; dx++)
								{
									int px = x + dx, py = y + dy;
									if (data[py * w + px].A <= 40)
										continue;
									mask[(py - ry0) * rw + (px - rx0)] = true;
									count++;
									if (px < minX) minX = px;
									if (px > maxX) maxX = px;
									if (py < minY) minY = py;
									if (py > maxY) maxY = py;
								}
						}
					if (count < minPx)
						continue;
					int bw = maxX - minX + 1, bh = maxY - minY + 1;
					if (bw < minSide || bh < minSide)
						continue;
					if ((float)System.Math.Max(bw, bh) / System.Math.Min(bw, bh) > 2.2f)
						continue;
					float fill = count / (float)(bw * bh);
					if (fill < 0.45f || fill > 0.86f)
						continue;
					int corners = 0;
					if (mask[(minY - ry0) * rw + (minX - rx0)]) corners++;
					if (mask[(minY - ry0) * rw + (maxX - rx0)]) corners++;
					if (mask[(maxY - ry0) * rw + (minX - rx0)]) corners++;
					if (mask[(maxY - ry0) * rw + (maxX - rx0)]) corners++;
					if (corners >= 3)
						continue;
					var pixels = new Color[bw * bh];
					for (int y = 0; y < bh; y++)
						for (int x = 0; x < bw; x++)
						{
							int px = minX + x, py = minY + y;
							if (mask[(py - ry0) * rw + (px - rx0)])
								pixels[y * bw + x] = data[py * w + px];
						}
					var tex = new Texture2D(gd, bw, bh);
					tex.SetData(pixels);
					yield return (tex, new Vector2(minX + bw * 0.5f, minY + bh * 0.5f) - center);
				}
		}

		static IEnumerable<(Texture2D, Vector2)> Shatter(Color[] data, int w, int h, float cell)
		{
			cell = System.Math.Max(6f, cell);
			int gw = System.Math.Max(1, (int)System.MathF.Ceiling(w / cell)), gh = System.Math.Max(1, (int)System.MathF.Ceiling(h / cell));
			var seeds = new Vector2[gw * gh];
			var weight = new float[gw * gh];
			for (int gy = 0; gy < gh; gy++)
				for (int gx = 0; gx < gw; gx++)
				{
					int i = gy * gw + gx;
					seeds[i] = new Vector2((gx + 0.5f + Main.rand.NextFloat(-0.45f, 0.45f)) * cell, (gy + 0.5f + Main.rand.NextFloat(-0.45f, 0.45f)) * cell);
					weight[i] = Main.rand.NextFloat(0.65f, 1.45f);
				}
			int salt = Main.rand.Next(1 << 20);
			float wobble = cell * 0.35f, freq = 1f / (cell * 0.45f);
			var label = new int[w * h];
			var count = new int[seeds.Length];
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					int at = y * w + x;
					if (data[at].A <= 40)
					{
						label[at] = -1;
						continue;
					}
					var pos = new Vector2(x + 0.5f + (Noise(x * freq, y * freq, salt) - 0.5f) * 2f * wobble, y + 0.5f + (Noise(x * freq, y * freq, salt + 7919) - 0.5f) * 2f * wobble);
					int cx = System.Math.Clamp((int)(pos.X / cell), 0, gw - 1), cy = System.Math.Clamp((int)(pos.Y / cell), 0, gh - 1);
					int best = -1;
					float bestD = float.MaxValue;
					for (int gy = System.Math.Max(0, cy - 2); gy <= System.Math.Min(gh - 1, cy + 2); gy++)
						for (int gx = System.Math.Max(0, cx - 2); gx <= System.Math.Min(gw - 1, cx + 2); gx++)
						{
							int i = gy * gw + gx;
							float d = Vector2.Distance(pos, seeds[i]) / weight[i];
							if (d < bestD)
							{
								bestD = d;
								best = i;
							}
						}
					label[at] = best;
					count[best]++;
				}
			var minX = new int[seeds.Length];
			var minY = new int[seeds.Length];
			var maxX = new int[seeds.Length];
			var maxY = new int[seeds.Length];
			System.Array.Fill(minX, int.MaxValue);
			System.Array.Fill(minY, int.MaxValue);
			System.Array.Fill(maxX, -1);
			System.Array.Fill(maxY, -1);
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					int l = label[y * w + x];
					if (l < 0)
						continue;
					minX[l] = System.Math.Min(minX[l], x);
					minY[l] = System.Math.Min(minY[l], y);
					maxX[l] = System.Math.Max(maxX[l], x);
					maxY[l] = System.Math.Max(maxY[l], y);
				}
			var center = new Vector2(w, h) * 0.5f;
			for (int l = 0; l < seeds.Length; l++)
			{
				if (count[l] < 6)
					continue;
				int bw = maxX[l] - minX[l] + 1, bh = maxY[l] - minY[l] + 1;
				var pixels = new Color[bw * bh];
				for (int y = 0; y < bh; y++)
					for (int x = 0; x < bw; x++)
					{
						int src = (minY[l] + y) * w + minX[l] + x;
						if (label[src] == l)
							pixels[y * bw + x] = data[src];
					}
				var tex = new Texture2D(Main.graphics.GraphicsDevice, bw, bh);
				tex.SetData(pixels);
				yield return (tex, new Vector2(minX[l] + bw * 0.5f, minY[l] + bh * 0.5f) - center);
			}
		}

		static float Noise(float x, float y, int salt)
		{
			int x0 = (int)System.MathF.Floor(x), y0 = (int)System.MathF.Floor(y);
			float fx = x - x0, fy = y - y0;
			fx = fx * fx * (3f - 2f * fx);
			fy = fy * fy * (3f - 2f * fy);
			float a = Hash(x0, y0, salt), b = Hash(x0 + 1, y0, salt), c = Hash(x0, y0 + 1, salt), d = Hash(x0 + 1, y0 + 1, salt);
			return MathHelper.Lerp(MathHelper.Lerp(a, b, fx), MathHelper.Lerp(c, d, fx), fy);
		}

		static float Hash(int x, int y, int salt)
		{
			uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
			h = (h ^ (h >> 13)) * 1274126177u;
			h ^= h >> 16;
			return (h & 0xFFFFFF) / (float)0xFFFFFF;
		}

		static int Side(float size)
		{
			int side = System.Math.Clamp((int)System.MathF.Round(size / PieceSize), 1, MaxSide);
			return System.Math.Max(side, System.Math.Min(BigMaxSide, (int)System.MathF.Ceiling(size / BigPiece)));
		}

		static void Tighten(Color[] data, int width, ref int x0, ref int y0, ref int x1, ref int y1)
		{
			int minX = x1, minY = y1, maxX = x0 - 1, maxY = y0 - 1;
			for (int y = y0; y < y1; y++)
				for (int x = x0; x < x1; x++)
					if (data[y * width + x].A > 40)
					{
						if (x < minX) minX = x;
						if (x > maxX) maxX = x;
						if (y < minY) minY = y;
						if (y > maxY) maxY = y;
					}
			if (maxX < minX)
				return;
			x0 = minX;
			y0 = minY;
			x1 = maxX + 1;
			y1 = maxY + 1;
		}

		static Vector2 Box(Piece p)
		{
			float w = p.Source.Width * p.Scale, h = p.Source.Height * p.Scale;
			float c = System.Math.Abs(System.MathF.Cos(p.Rotation)), sn = System.Math.Abs(System.MathF.Sin(p.Rotation));
			return new Vector2(System.Math.Max(2f, w * c + h * sn), System.Math.Max(2f, w * sn + h * c));
		}

		static float Hit(Piece p) => System.Math.Max(4f, System.Math.Min(p.Source.Width, p.Source.Height) * p.Scale);

		static Vector2 DrawPosition(Piece p) => (p.Position + new Vector2(0f, (Hit(p) - Box(p).Y) * 0.5f) - Main.screenPosition).Floor();

		static bool Opaque(Color[] data, int width, int x0, int y0, int x1, int y1)
		{
			int count = 0, need = System.Math.Max(4, (x1 - x0) * (y1 - y0) / 8);
			for (int y = y0; y < y1; y++)
				for (int x = x0; x < x1; x++)
					if (data[y * width + x].A > 40 && ++count >= need)
						return true;
			return false;
		}

		static void Trim()
		{
			int alive = 0;
			foreach (var p in pieces)
				if (!p.Dying)
					alive++;
			for (int i = 0; i < pieces.Count && alive > Limit; i++)
				if (!pieces[i].Dying)
				{
					pieces[i].Dying = true;
					alive--;
				}
		}

		public override void PostUpdateDusts()
		{
			if (Main.dedServ)
				return;
			for (int i = pieces.Count - 1; i >= 0; i--)
			{
				var p = pieces[i];
				p.Age++;
				if (p.Dying)
				{
					p.Fade += 1f / QuickFade;
					if (p.Fade >= 1f)
					{
						Drop(p);
						pieces.RemoveAt(i);
						continue;
					}
				}
				float side = Hit(p);
				var size = new Vector2(side);
				var corner = p.Position - size * 0.5f;
				if (Collision.SolidCollision(corner, (int)side, (int)side))
				{
					p.Position.Y -= 2f;
					p.Velocity.Y = System.Math.Min(p.Velocity.Y, 0f);
					p.Velocity.X *= 0.5f;
					continue;
				}
				if (p.Settled)
				{
					if (Collision.SolidCollision(corner + new Vector2(0f, 2f), (int)side, (int)side, true))
					{
						float flat = System.MathF.Round(p.Rotation / MathHelper.PiOver2) * MathHelper.PiOver2;
						p.Rotation += (flat - p.Rotation) * 0.35f;
						p.Rest++;
						if (!p.Dying && p.Rest >= RestTicks)
							p.Dying = true;
						continue;
					}
					p.Settled = false;
				}
				p.Velocity.Y = System.Math.Min(p.Velocity.Y + 0.3f, 10f);
				var before = p.Velocity;
				var slope = Collision.SlopeCollision(corner, p.Velocity, (int)side, (int)side, 0.3f, false);
				corner = new Vector2(slope.X, slope.Y);
				p.Velocity = new Vector2(slope.Z, slope.W);
				var afterSlope = p.Velocity;
				p.Velocity = Collision.TileCollision(corner, p.Velocity, (int)side, (int)side, false, false);
				bool grounded = (before.Y > 0f && p.Velocity.Y < before.Y - 0.01f) || afterSlope != before;
				if (p.Velocity.X != afterSlope.X)
				{
					p.Velocity.X = -afterSlope.X * 0.4f;
					p.Spin *= -0.6f;
				}
				if (grounded)
				{
					if (before.Y > 2.5f && p.Velocity.Y >= 0f)
						p.Velocity.Y = -before.Y * 0.3f;
					p.Velocity.X *= 0.8f;
					p.Spin = p.Spin * 0.6f + p.Velocity.X * 0.04f;
				}
				p.Spin *= 0.98f;
				p.Position = corner + size * 0.5f + p.Velocity;
				p.Rotation += p.Spin;
				if (p.Velocity.LengthSquared() > 4f)
					Blood.Trail(p.Position, p.Blood);
				p.Slow = p.Velocity.LengthSquared() < 0.25f ? p.Slow + 1 : 0;
				bool resting = p.Slow >= 8 || (grounded && System.Math.Abs(p.Velocity.X) < 0.3f && System.Math.Abs(p.Velocity.Y) < 0.5f);
				if (resting)
				{
					p.Settled = true;
					p.Spin = 0f;
					p.Velocity = Vector2.Zero;
				}
				if (resting || p.Rest > 0f)
					p.Rest++;
				if (!p.Dying && (p.Rest >= RestTicks || p.Age >= RestTicks * 2f))
					p.Dying = true;
				if (p.Position.Y > Main.maxTilesY * 16f)
				{
					Drop(p);
					pieces.RemoveAt(i);
				}
			}
		}

		static void DrawNPCs(On_Main.orig_DrawNPCs orig, Main self, bool behindTiles)
		{
			orig(self, behindTiles);
			if (behindTiles || pieces.Count == 0)
				return;
			var sb = Main.spriteBatch;
			double now = FrameTime.GameClock;
			bool flashOn = JuicyConfig.Instance?.KillFlash ?? true;
			Restart(sb, FlashShader.Get(1f, Color.Black));
			foreach (var p in pieces)
				if (!p.Plain && p.Tint.A >= 230)
					foreach (var d in p.Big ? ThickOutline : Outline)
						DrawPiece(sb, p, Color.White * (0.9f * (1f - p.Fade)), d);
			Restart(sb, null);
			foreach (var p in pieces)
			{
				float alpha = 1f - p.Fade;
				var light = Lighting.GetColor((int)(p.Position.X / 16f), (int)((p.Position.Y - 2f) / 16f));
				DrawPiece(sb, p, p.Tint.MultiplyRGBA(light) * alpha, Vector2.Zero);
				if (p.Overlay != default)
					DrawPiece(sb, p, OverlayColor(p.Overlay, light) * alpha, Vector2.Zero);
			}
			if (!flashOn)
				return;
			bool begun = false;
			foreach (var p in pieces)
			{
				float flash = KillGhosts.Opacity(now - p.Born);
				if (flash <= 0.01f)
					continue;
				Restart(sb, FlashShader.Get(1f, KillGhosts.KillColor, flash));
				DrawPiece(sb, p, Color.White, Vector2.Zero);
				begun = true;
			}
			if (begun)
				Restart(sb, null);
		}

		static readonly Vector2[] Outline = { new(-1f, 0f), new(1f, 0f), new(0f, -1f), new(0f, 1f) };

		static readonly Vector2[] ThickOutline =
		{
			new(-2f, 0f), new(2f, 0f), new(0f, -2f), new(0f, 2f),
			new(-1f, -1f), new(1f, -1f), new(-1f, 1f), new(1f, 1f),
			new(-2f, -1f), new(2f, -1f), new(-2f, 1f), new(2f, 1f),
			new(-1f, -2f), new(1f, -2f), new(-1f, 2f), new(1f, 2f),
		};

		static Color OverlayColor(Color color, Color light) => new(
			System.Math.Max(0, color.R - (255 - light.R)),
			System.Math.Max(0, color.G - (255 - light.G)),
			System.Math.Max(0, color.B - (255 - light.B)),
			System.Math.Max(0, color.A - (255 - light.A)));

		static void DrawPiece(SpriteBatch sb, Piece p, Color color, Vector2 offset)
		{
			var origin = new Vector2(p.Source.Width, p.Source.Height) * 0.5f;
			sb.Draw(p.Texture, DrawPosition(p) + offset, p.Source, color, p.Rotation, origin, p.Scale, p.Effects, 0f);
		}

		static void Restart(SpriteBatch sb, Effect effect)
		{
			sb.End();
			sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);
		}
	}
}
