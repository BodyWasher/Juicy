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
	public class SwingPlayer : ModPlayer
	{
		static readonly Player.CompositeArmStretchAmount[] Stretches =
		{
			Player.CompositeArmStretchAmount.Full,
			Player.CompositeArmStretchAmount.ThreeQuarters,
			Player.CompositeArmStretchAmount.Quarter,
			Player.CompositeArmStretchAmount.None,
		};

		const double ComboReset = 0.5;
		const int TrailSamples = 6;
		const float TrailStep = 0.4f;
		const float TrailAlpha = 0.3f;

		public static List<JuicyAnimation> Set, Tools, Raise;
		static readonly Dictionary<System.Type, bool> customSwing = new();

		public static void ClearCache() => customSwing.Clear();

		static bool HasCustomSwing(Item item)
		{
			var mod = item.ModItem;
			if (mod == null)
				return false;
			var t = mod.GetType();
			if (customSwing.TryGetValue(t, out bool custom))
				return custom;
			var useStyle = t.GetMethod(nameof(ModItem.UseStyle), new[] { typeof(Player), typeof(Rectangle) });
			var useFrame = t.GetMethod(nameof(ModItem.UseItemFrame), new[] { typeof(Player) });
			custom = (useStyle != null && useStyle.DeclaringType != typeof(ModItem)) || (useFrame != null && useFrame.DeclaringType != typeof(ModItem));
			customSwing[t] = custom;
			return custom;
		}

		int lastAnimation;
		int type;
		int variant;
		List<JuicyAnimation> pool;
		double start = double.NaN;
		double duration = 1.0;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.WeaponSwing ?? true);
		static bool ToolsOn => JuicyConfig.On && (JuicyConfig.Instance?.ToolSwing ?? true);
		static bool RaiseOn => JuicyConfig.On && (JuicyConfig.Instance?.RaiseItems ?? true);

		public static bool Fits(Item item) => item != null && !item.IsAir && JuicyConfig.Animates(item) && item.useStyle == ItemUseStyleID.Swing && !item.noUseGraphic
			&& !item.channel && item.damage > 0 && item.DamageType.CountsAsClass(DamageClass.Melee) && item.pick <= 0 && item.hammer <= 0
			&& item.createTile < 0 && item.createWall < 0 && !HasCustomSwing(item);

		public static bool FitsTool(Item item) => item != null && !item.IsAir && JuicyConfig.Animates(item) && item.useStyle == ItemUseStyleID.Swing && !item.noUseGraphic && (item.pick > 0 || item.hammer > 0);

		public static bool FitsRaise(Item item) => item != null && !item.IsAir && JuicyConfig.Animates(item) && item.useStyle == ItemUseStyleID.HoldUp && !item.noUseGraphic && item.holdStyle == 0;

		public static bool IsSummon(Item item) => ItemID.Sets.SortingPriorityBossSpawns[item.type] >= 0;

		static List<JuicyAnimation> PoolFor(Item item)
		{
			if (Enabled && Fits(item))
				return Set;
			if (ToolsOn && FitsTool(item))
				return Tools;
			if (RaiseOn && FitsRaise(item))
				return Raise;
			return null;
		}

		public bool Raising => pool != null && pool == Raise;

		JuicyAnimation Anim => pool[variant % pool.Count];

		public bool Active => pool is { Count: > 0 } && !double.IsNaN(start) && Player.itemAnimation > 0 && Player.heldProj < 0 && !Player.dead
			&& Player.gravDir == 1f && Player.HeldItem.type == type && PoolFor(Player.HeldItem) == pool;

		public override void PostUpdate()
		{
			if (Main.dedServ)
				return;
			int anim = Player.itemAnimation;
			var next = PoolFor(Player.HeldItem);
			if (anim > 0 && (lastAnimation <= 0 || anim > lastAnimation) && next is { Count: > 0 })
			{
				double now = FrameTime.GameClock;
				int max = System.Math.Max(1, Player.itemAnimationMax);
				bool combo = !double.IsNaN(start) && type == Player.HeldItem.type && pool == next && now - (start + duration) < ComboReset;
				pool = next;
				if (pool == Raise)
					variant = IsSummon(Player.HeldItem) ? 0 : 1;
				else
					variant = combo ? (variant + 1) % pool.Count : 0;
				type = Player.HeldItem.type;
				duration = max / 60.0;
				start = now - (max - anim) / 60.0;
			}
			lastAnimation = anim;
		}

		float Progress
		{
			get
			{
				int max = System.Math.Max(1, Player.itemAnimationMax);
				float game = 1f - Player.itemAnimation / (float)max;
				float smooth = (float)((FrameTime.GameClock - start) / duration);
				return MathHelper.Clamp(MathHelper.Clamp(smooth, game, game + 1f / max), 0f, 1f);
			}
		}

		public float Tick => Progress * Anim.Length;

		public void Sample(float tick, out Vector2 hand, out float rotation, out float arm, out int stretch)
		{
			var pose = Anim.Sample(tick);
			int dir = Player.direction;
			arm = pose.Arm * dir;
			float extra = pool == Set ? SwordGrip.Get(Player.HeldItem).AngleOffset : 0f;
			rotation = pose.Rotation * dir + (Anim.Flip ? (MathHelper.PiOver2 - extra) * dir : extra * dir);
			stretch = System.Math.Clamp(pose.Stretch, 0, Stretches.Length - 1);
			hand = Player.GetFrontHandPosition(Stretches[stretch], arm);
		}

		public bool EventActive(string name, float tick) => Anim.EventActive(name, tick);

		public void Weapon(out Texture2D tex, out Rectangle src, out Vector2 pivot, out SpriteEffects fx, out float scale)
		{
			var item = Player.HeldItem;
			Main.instance.LoadItem(item.type);
			tex = TextureAssets.Item[item.type].Value;
			src = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(tex) : tex.Bounds;
			var grip = pool == Set ? SwordGrip.Get(item) : default;
			if (grip.Custom)
				pivot = grip.Pivot;
			else
			{
				var frame = Anim.Frame;
				var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(src.Width, src.Height);
				pivot = Anim.Pivot / size * new Vector2(src.Width, src.Height);
			}
			fx = SpriteEffects.None;
			if ((Player.direction < 0) != Anim.Flip)
			{
				fx = SpriteEffects.FlipHorizontally;
				pivot.X = src.Width - pivot.X;
			}
			scale = Player.GetAdjustedItemScale(item);
		}

		public void Blade(float tick, out Vector2 grip, out Vector2 tip)
		{
			Sample(tick, out grip, out float rot, out _, out _);
			Weapon(out _, out var src, out var pivot, out var fx, out float scale);
			float x = fx == SpriteEffects.FlipHorizontally ? 0f : src.Width;
			tip = grip + ((new Vector2(x, 0f) - pivot) * scale).RotatedBy(rot);
		}

		public float BladeAngle(float tick)
		{
			Blade(tick, out var grip, out var tip);
			return (tip - grip).ToRotation();
		}

		public int SweepSign()
		{
			float tick = Tick;
			float d = MathHelper.WrapAngle(BladeAngle(System.Math.Min(tick + 0.5f, Anim.Length)) - BladeAngle(System.Math.Max(tick - 0.5f, 0f)));
			return d >= 0f ? 1 : -1;
		}

		public override void HideDrawLayers(PlayerDrawSet drawInfo)
		{
			if (Active)
				PlayerDrawLayers.HeldItem.Hide();
		}

		public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
		{
			if (!Active)
				return;
			Sample(Tick, out _, out _, out float arm, out int stretch);
			drawInfo.compositeFrontArmRotation = arm;
			drawInfo.compFrontArmFrame = new Rectangle(7 * 40, stretch * 56, 40, 56);
			drawInfo.compShoulderOverFrontArm = true;
		}

		public void DrawEffects(SpriteBatch sb)
		{
			float tick = Tick;
			Weapon(out var tex, out var src, out var pivot, out var fx, out float scale);
			for (int i = TrailSamples; i >= 1; i--)
			{
				float t = tick - i * TrailStep;
				if (t < 0f || !EventActive("trail", t))
					continue;
				Sample(t, out var hand, out float rot, out _, out _);
				var at = BodyMotionPlayer.Warp(Player, hand + new Vector2(0f, Player.gfxOffY), ref rot) - Main.screenPosition;
				Draw(sb, tex, at, src, rot, pivot, scale, fx, TrailAlpha * (1f - i / (TrailSamples + 1f)));
			}
		}

		public void DrawFlash(SpriteBatch sb)
		{
			float tick = Tick;
			if (!EventActive("hit", tick))
				return;
			Weapon(out var tex, out var src, out var pivot, out var fx, out float scale);
			Sample(tick, out var hand, out float rot, out _, out _);
			var at = BodyMotionPlayer.Warp(Player, hand + new Vector2(0f, Player.gfxOffY), ref rot) - Main.screenPosition;
			float fade = 1f;
			foreach (var e in Anim.Events)
				if (e.Name == "hit" && tick >= e.Start && tick < e.Start + e.Length)
					fade = 1f - (tick - e.Start) / System.Math.Max(0.01f, e.Length);
			Draw(sb, tex, at, src, rot, pivot, scale, fx, 0.85f * fade);
		}

		static void Draw(SpriteBatch sb, Texture2D tex, Vector2 pos, Rectangle src, float rot, Vector2 pivot, float scale, SpriteEffects fx, float opacity)
		{
			var effect = FlashShader.Get(1f, Color.White, opacity);
			if (effect == null)
				return;
			sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);
			sb.Draw(tex, pos.Floor(), src, Color.White, rot, pivot, scale, fx, 0f);
			sb.End();
		}
	}

	public class SwingLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => drawInfo.drawPlayer.TryGetModPlayer(out SwingPlayer p) && p.Active;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			var player = drawInfo.drawPlayer;
			var p = player.GetModPlayer<SwingPlayer>();
			p.Sample(p.Tick, out var hand, out float rot, out _, out _);
			p.Weapon(out var tex, out var src, out var pivot, out var fx, out float scale);
			var item = player.HeldItem;
			var light = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
			var pos = (hand + (drawInfo.Position - player.position) - Main.screenPosition).Floor();
			drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetAlpha(light), rot, pivot, scale, fx, 0));
			if (item.color != default)
				drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetColor(light), rot, pivot, scale, fx, 0));
		}
	}

	public static class DustRemap
	{
		static readonly bool[] was = new bool[Main.maxDust + 1];

		public static void Snapshot()
		{
			for (int i = 0; i < Main.maxDust; i++)
				was[i] = Main.dust[i].active;
		}

		public static IEnumerable<Dust> Spawned()
		{
			for (int i = 0; i < Main.maxDust; i++)
				if (Main.dust[i].active && !was[i])
					yield return Main.dust[i];
		}
	}

	public class SlashFollow : GlobalProjectile
	{
		static readonly HashSet<int> Slashes = new()
		{
			ProjectileID.NightsEdge, ProjectileID.TrueNightsEdge, ProjectileID.LightsBane, ProjectileID.BloodButcherer, ProjectileID.BladeOfGrass,
			ProjectileID.Muramasa, ProjectileID.Volcano, ProjectileID.Excalibur, ProjectileID.TrueExcalibur, ProjectileID.TerraBlade2,
		};

		float savedRotation, savedDirection;
		bool swapped;

		public override bool InstancePerEntity => true;

		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => Slashes.Contains(entity.type);

		static SwingPlayer Owner(Projectile projectile)
		{
			if (Main.dedServ || projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
				return null;
			return Main.player[projectile.owner].TryGetModPlayer(out SwingPlayer p) && p.Active ? p : null;
		}

		public override bool PreAI(Projectile projectile)
		{
			if (Owner(projectile) != null)
				DustRemap.Snapshot();
			return true;
		}

		public override void PostAI(Projectile projectile)
		{
			var p = Owner(projectile);
			if (p == null)
				return;
			float target = p.BladeAngle(p.Tick);
			bool mirror = p.SweepSign() != System.Math.Sign(projectile.ai[0]);
			var center = projectile.Center;
			foreach (var d in DustRemap.Spawned())
			{
				d.position = center + Map(d.position - center, projectile.rotation, target, mirror);
				d.velocity = Map(d.velocity, projectile.rotation, target, mirror);
			}
		}

		static Vector2 Map(Vector2 v, float from, float to, bool mirror)
		{
			var u = v.RotatedBy(-from);
			if (mirror)
				u.Y = -u.Y;
			return u.RotatedBy(to);
		}

		public override bool PreDraw(Projectile projectile, ref Color lightColor)
		{
			swapped = false;
			var p = Owner(projectile);
			if (p == null)
				return true;
			savedRotation = projectile.rotation;
			savedDirection = projectile.ai[0];
			projectile.rotation = p.BladeAngle(p.Tick);
			if (p.SweepSign() != System.Math.Sign(projectile.ai[0]))
				projectile.ai[0] = -projectile.ai[0];
			swapped = true;
			return true;
		}

		public override void PostDraw(Projectile projectile, Color lightColor)
		{
			if (!swapped)
				return;
			projectile.rotation = savedRotation;
			projectile.ai[0] = savedDirection;
			swapped = false;
		}
	}

	public class SwingEffects : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;
			SwingPlayer.Set = JuicyAnimationSet.Load(Mod, "Assets/Animations/swing.json");
			SwingPlayer.Tools = JuicyAnimationSet.Load(Mod, "Assets/Animations/pickaxe.json");
			SwingPlayer.Raise = JuicyAnimationSet.Load(Mod, "Assets/Animations/raise.json");
			On_Main.DrawPlayers_AfterProjectiles += DrawAfterPlayers;
			On_Player.ItemCheck_EmitUseVisuals += EmitUseVisuals;
		}

		static Rectangle EmitUseVisuals(On_Player.orig_ItemCheck_EmitUseVisuals orig, Player self, Item item, Rectangle itemRectangle)
		{
			if (Main.dedServ || !self.TryGetModPlayer(out SwingPlayer p) || !p.Active)
				return orig(self, item, itemRectangle);
			DustRemap.Snapshot();
			var result = orig(self, item, itemRectangle);
			p.Blade(p.Tick, out var grip, out var tip);
			foreach (var d in DustRemap.Spawned())
				d.position = Vector2.Lerp(grip, tip, Main.rand.NextFloat(0.25f, 1f)) - new Vector2(4f) + Main.rand.NextVector2Square(-3f, 3f);
			return result;
		}

		public override void Unload()
		{
			SwingPlayer.Set = SwingPlayer.Tools = SwingPlayer.Raise = null;
			SwingPlayer.ClearCache();
		}

		static void DrawAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
		{
			foreach (var player in Main.ActivePlayers)
				if (!player.outOfRange && player.TryGetModPlayer(out SwingPlayer p) && p.Active)
					p.DrawEffects(Main.spriteBatch);
			orig(self);
			foreach (var player in Main.ActivePlayers)
				if (!player.outOfRange && player.TryGetModPlayer(out SwingPlayer p) && p.Active && p.Raising)
					p.DrawFlash(Main.spriteBatch);
		}
	}
}
