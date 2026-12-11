using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public readonly record struct SwordGripInfo(Vector2 Pivot, float AngleOffset, bool Diagonal, bool Custom);

	public static class SwordGrip
	{
		static readonly Dictionary<int, SwordGripInfo> cache = new();

		public static void Clear() => cache.Clear();

		public static SwordGripInfo Get(Item item)
		{
			if (item == null || item.IsAir || Main.dedServ)
				return default;
			if (cache.TryGetValue(item.type, out var info))
				return info;
			Main.instance.LoadItem(item.type);
			var asset = TextureAssets.Item[item.type];
			if (asset == null || !asset.IsLoaded || asset.Value == null)
				return default;
			var tex = asset.Value;
			var src = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(tex) : tex.Bounds;
			if (src.Width <= 0 || src.Height <= 0 || src.Width * src.Height > 262144)
			{
				cache[item.type] = default;
				return default;
			}
			var data = new Color[src.Width * src.Height];
			tex.GetData(0, src, data, 0, data.Length);
			int w = src.Width, h = src.Height;
			int px = -1, py = -1, bestPommel = int.MaxValue;
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					if (data[y * w + x].A <= 40)
						continue;
					int d = x * x + (h - 1 - y) * (h - 1 - y);
					if (d < bestPommel)
					{
						bestPommel = d;
						px = x;
						py = y;
					}
				}
			if (px < 0)
			{
				cache[item.type] = default;
				return default;
			}
			int tx = px, ty = py, bestTip = -1;
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					if (data[y * w + x].A <= 40)
						continue;
					int dx = x - px, dy = y - py;
					int d = dx * dx + dy * dy;
					if (d > bestTip)
					{
						bestTip = d;
						tx = x;
						ty = y;
					}
				}
			float vx = tx - px, vy = ty - py;
			float len = System.MathF.Sqrt(vx * vx + vy * vy);
			float ang = System.MathF.Atan2(vy, vx);
			bool diagonal = len >= 24f && vx > 0f && vy < 0f && ang > -1.35f && ang < -0.25f
				&& px < w * 0.4f && py > h * 0.6f && tx > w * 0.45f && ty < h * 0.45f;
			if (!diagonal)
			{
				cache[item.type] = default;
				return default;
			}
			float angleOffset = -MathHelper.PiOver4 - ang;
			float gripDist = MathHelper.Clamp(len * 0.11f, 4f, 16f);
			var pivot = new Vector2(px + vx / len * gripDist, py + vy / len * gripDist);
			bool custom = w > 54 || h > 54 || System.MathF.Abs(angleOffset) > 0.1f || px > 4 || h - 1 - py > 4;
			info = new SwordGripInfo(pivot, angleOffset, true, custom);
			cache[item.type] = info;
			return info;
		}
	}

	public class HeldItemPlayer : ModPlayer
	{
		public const int Sword = 0, Dagger = 1, Tool = 2, Block = 3, Staff = 4, Spear = 5, Consumable = 6, Misc = 7;

		static readonly Player.CompositeArmStretchAmount[] Stretches =
		{
			Player.CompositeArmStretchAmount.Full,
			Player.CompositeArmStretchAmount.ThreeQuarters,
			Player.CompositeArmStretchAmount.Quarter,
			Player.CompositeArmStretchAmount.None,
		};

		public static List<JuicyAnimation> Set;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.HeldItems ?? true);

		public static int Category(Item item)
		{
			if (item.pick > 0 || item.axe > 0 || item.hammer > 0)
				return Tool;
			if (item.createTile >= 0 || item.createWall >= 0)
				return Block;
			if (ItemID.Sets.Spears[item.type])
				return Spear;
			if (item.useStyle == ItemUseStyleID.Rapier)
				return Dagger;
			if (Item.staff[item.type] || item.DamageType.CountsAsClass(DamageClass.Summon) && item.useStyle == ItemUseStyleID.Swing && !item.noUseGraphic)
				return Staff;
			if (item.damage > 0 && item.DamageType.CountsAsClass(DamageClass.Melee) && !ItemID.Sets.Yoyo[item.type])
			{
				if (item.useStyle == ItemUseStyleID.Swing && !item.noUseGraphic)
					return Sword;
				if (SwordGrip.Get(item).Diagonal)
					return Sword;
			}
			if (item.useStyle == ItemUseStyleID.DrinkLiquid || item.useStyle == ItemUseStyleID.DrinkLong || item.useStyle == ItemUseStyleID.DrinkOld || item.useStyle == ItemUseStyleID.EatFood)
				return Consumable;
			return Misc;
		}

		public bool Active
		{
			get
			{
				var p = Player;
				if (!Enabled || Set == null || Main.dedServ || p.dead || p.itemAnimation > 0 || p.gravDir != 1f || p.mount.Active || p.pulley || p.sitting.isSitting
					|| p.sleeping.isSleeping || p.frozen || p.webbed || p.stoned || p.CCed || p.compositeFrontArm.enabled || p.heldProj >= 0 || p.shimmering)
					return false;
				var item = p.HeldItem;
				if (item == null || item.IsAir || item.holdStyle != 0 || RecoilPlayer.Fits(item) || !JuicyConfig.Animates(item))
					return false;
				return !(p.TryGetModPlayer(out HeldWeaponPlayer gun) && gun.Active);
			}
		}

		public JuicyAnimation Anim => Set[System.Math.Min(Category(Player.HeldItem), Set.Count - 1)];

		public void Arm(float sway, out float arm, out int stretch)
		{
			var pose = Anim.Sample(0f);
			arm = (pose.Arm + sway) * Player.direction;
			stretch = System.Math.Clamp(pose.Stretch, 0, Stretches.Length - 1);
		}

		public void Pose(float sway, out Vector2 hand, out float rotation)
		{
			var pose = Anim.Sample(0f);
			Arm(sway, out float arm, out int stretch);
			float extra = Category(Player.HeldItem) == Sword ? SwordGrip.Get(Player.HeldItem).AngleOffset : 0f;
			rotation = (pose.Rotation + extra + sway) * Player.direction;
			hand = Player.GetFrontHandPosition(Stretches[stretch], arm) + new Vector2(0f, Player.gfxOffY);
		}

		public static Vector2 Pivot(JuicyAnimation anim, Rectangle src, Item item = null, bool sword = false)
		{
			if (sword && item != null)
			{
				var grip = SwordGrip.Get(item);
				if (grip.Custom)
					return grip.Pivot;
			}
			var frame = anim.Frame;
			var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(src.Width, src.Height);
			return anim.Pivot / size * new Vector2(src.Width, src.Height);
		}
	}

	public class HeldItemLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => drawInfo.drawPlayer.TryGetModPlayer(out HeldItemPlayer p) && p.Active;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			var player = drawInfo.drawPlayer;
			var held = player.GetModPlayer<HeldItemPlayer>();
			float sway = player.TryGetModPlayer(out BodyMotionPlayer body) ? body.ArmSway : 0f;
			held.Pose(sway, out var hand, out float rot);
			var item = player.HeldItem;
			Main.instance.LoadItem(item.type);
			var tex = TextureAssets.Item[item.type].Value;
			var src = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(tex) : tex.Bounds;
			var pivot = HeldItemPlayer.Pivot(held.Anim, src, item, HeldItemPlayer.Category(item) == HeldItemPlayer.Sword);
			var fx = SpriteEffects.None;
			if (player.direction < 0)
			{
				fx = SpriteEffects.FlipHorizontally;
				pivot.X = src.Width - pivot.X;
			}
			float scale = player.GetAdjustedItemScale(item);
			var light = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
			var pos = (hand - Main.screenPosition).Floor();
			float alpha = drawInfo.shadow > 0f ? 1f - drawInfo.shadow : 1f;
			drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetAlpha(light) * alpha, rot, pivot, scale, fx, 0));
			if (item.color != default)
				drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetColor(light) * alpha, rot, pivot, scale, fx, 0));
			if (item.glowMask > 0 && item.glowMask < TextureAssets.GlowMask.Length)
				drawInfo.DrawDataCache.Add(new DrawData(TextureAssets.GlowMask[item.glowMask].Value, pos, src, new Color(250, 250, 250, item.alpha) * alpha, rot, pivot, scale, fx, 0));
		}
	}

	public class HeldItemSystem : ModSystem
	{
		public override void Load()
		{
			if (!Main.dedServ)
				HeldItemPlayer.Set = JuicyAnimationSet.Load(Mod, "Assets/Animations/hold.json");
		}

		public override void Unload()
		{
			HeldItemPlayer.Set = null;
			SwordGrip.Clear();
		}
	}
}
