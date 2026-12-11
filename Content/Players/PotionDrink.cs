using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class PotionDrinkPlayer : ModPlayer
	{
		static readonly Vector2 HandOffset = new(10f, -12f);
		static readonly Vector2 SampleSize = new(20f, 26f);

		public static JuicyAnimation Anim;

		public int ItemType;
		public double Since = double.NegativeInfinity;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.PotionDrink ?? true);

		public bool Playing => ItemType > 0 && Anim != null && Tick < Anim.Length;

		float Tick => (float)((FrameTime.GameClock - Since) * 60.0);

		public override void PostUpdate()
		{
			if (Main.dedServ || Anim == null)
				return;
			if (Playing && Enabled && Anim.EventActive("bubbles", Tick) && Main.rand.NextBool(3))
				Bubble();
			if (ItemType > 0 && Tick >= Anim.Length)
			{
				if (Enabled && Get(out var pos, out var rot, out var scale, out var fx))
					BottleDrops.Add(ItemType, pos, rot, scale, fx, Player.direction);
				ItemType = 0;
			}
		}

		void Bubble()
		{
			if (!Get(out var pos, out float rot, out var scale, out _) || ItemType >= TextureAssets.Item.Length)
				return;
			float height = TextureAssets.Item[ItemType].Height() * scale.Y;
			var mouth = pos + new Vector2(0f, -height).RotatedBy(rot);
			var d = Dust.NewDustPerfect(mouth, DustID.BreatheBubble, new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-1.4f, -0.6f)), 0, default, Main.rand.NextFloat(0.5f, 0.8f));
			d.noGravity = true;
		}

		public void Start(Item item)
		{
			if (Main.dedServ || Anim == null || !Enabled || item == null || item.IsAir || item.useStyle != ItemUseStyleID.DrinkLiquid)
				return;
			ItemType = item.type;
			Since = FrameTime.GameClock;
		}

		public override void HideDrawLayers(PlayerDrawSet drawInfo)
		{
			if (Playing && Enabled)
				PlayerDrawLayers.HeldItem.Hide();
		}

		public bool Get(out Vector2 world, out float rotation, out Vector2 scale, out SpriteEffects fx)
		{
			world = default;
			rotation = 0f;
			scale = Vector2.One;
			fx = SpriteEffects.None;
			if (ItemType <= 0 || Anim == null)
				return false;
			var pose = Anim.Sample(System.Math.Min(Tick, Anim.Length)).Scaled(JuicyConfig.Strength);
			int dir = Player.direction;
			if (dir < 0)
			{
				pose = pose.Mirrored;
				fx = SpriteEffects.FlipHorizontally;
			}
			world = Player.Bottom + new Vector2(0f, Player.gfxOffY) + new Vector2(HandOffset.X * dir, HandOffset.Y) + pose.Offset;
			rotation = pose.Rotation;
			scale = pose.Scale;
			return true;
		}

		public static Vector2 Pivot(Texture2D tex, Rectangle src, SpriteEffects fx)
		{
			var p = Anim.Pivot / SampleSize * new Vector2(src.Width, src.Height);
			if (fx == SpriteEffects.FlipHorizontally)
				p.X = src.Width - p.X;
			return p;
		}

		public static Rectangle Source(int type, Texture2D tex) => Main.itemAnimations[type] != null ? Main.itemAnimations[type].GetFrame(tex) : tex.Bounds;
	}

	public class PotionDrinkItem : GlobalItem
	{
		public override void OnConsumeItem(Item item, Player player)
		{
			if (player.whoAmI == Main.myPlayer && player.TryGetModPlayer(out PotionDrinkPlayer p))
				p.Start(item);
		}
	}

	public class PotionDrinkLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => drawInfo.drawPlayer.TryGetModPlayer(out PotionDrinkPlayer p) && p.Playing;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			var p = drawInfo.drawPlayer.GetModPlayer<PotionDrinkPlayer>();
			if (drawInfo.shadow != 0f || !p.Get(out var world, out var rot, out var scale, out var fx))
				return;
			Main.instance.LoadItem(p.ItemType);
			var tex = TextureAssets.Item[p.ItemType].Value;
			var src = PotionDrinkPlayer.Source(p.ItemType, tex);
			var color = Lighting.GetColor((int)(world.X / 16f), (int)(world.Y / 16f));
			drawInfo.DrawDataCache.Add(new DrawData(tex, (world - Main.screenPosition).Floor(), src, color, rot, PotionDrinkPlayer.Pivot(tex, src, fx), scale, fx, 0));
		}
	}

	public class BottleDrops : ModSystem
	{
		const int Life = 45;
		const int FadeTicks = 15;

		class Drop
		{
			public int Type;
			public Vector2 Position, Velocity, Scale;
			public float Rotation, Spin, Age;
			public SpriteEffects Fx;
		}

		static readonly List<Drop> drops = new();

		public override void Load()
		{
			if (!Main.dedServ)
				PotionDrinkPlayer.Anim = JuicyAnimation.Load(Mod, "Assets/Animations/potion_drink.json");
		}

		public override void Unload()
		{
			drops.Clear();
			PotionDrinkPlayer.Anim = null;
		}

		public override void OnWorldUnload() => drops.Clear();

		public static void Add(int type, Vector2 pos, float rot, Vector2 scale, SpriteEffects fx, int dir)
		{
			if (drops.Count > 20)
				drops.RemoveAt(0);
			drops.Add(new Drop { Type = type, Position = pos, Rotation = rot, Scale = scale, Fx = fx, Velocity = new Vector2(dir * Main.rand.NextFloat(0.6f, 1.4f), Main.rand.NextFloat(-2.2f, -1.2f)), Spin = dir * Main.rand.NextFloat(0.15f, 0.3f) });
		}

		public override void PostDrawTiles()
		{
			if (drops.Count == 0)
				return;
			float step = FrameTime.Game * 60f;
			var sb = Main.spriteBatch;
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			for (int i = drops.Count - 1; i >= 0; i--)
			{
				var d = drops[i];
				d.Age += step;
				if (d.Age >= Life)
				{
					drops.RemoveAt(i);
					continue;
				}
				d.Velocity.Y = System.Math.Min(d.Velocity.Y + 0.25f * step, 10f);
				var next = d.Position + d.Velocity * step;
				if (Collision.SolidCollision(next - new Vector2(3f), 6, 6))
				{
					d.Velocity = new Vector2(d.Velocity.X * 0.5f, -d.Velocity.Y * 0.3f);
					d.Spin *= 0.5f;
				}
				else
					d.Position = next;
				d.Rotation += d.Spin * step;
				Main.instance.LoadItem(d.Type);
				var tex = TextureAssets.Item[d.Type].Value;
				var src = PotionDrinkPlayer.Source(d.Type, tex);
				float alpha = d.Age > Life - FadeTicks ? (Life - d.Age) / FadeTicks : 1f;
				var color = Lighting.GetColor((int)(d.Position.X / 16f), (int)(d.Position.Y / 16f)) * alpha;
				sb.Draw(tex, d.Position - Main.screenPosition, src, color, d.Rotation, PotionDrinkPlayer.Pivot(tex, src, d.Fx), d.Scale, d.Fx, 0f);
			}
			sb.End();
		}
	}
}
