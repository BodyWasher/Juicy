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
	public static class AimRig
	{
		static readonly float[] Lengths = { 10f, 8f, 6f, 4f };
		static readonly Vector2 Shoulder = new(-4f, -2f);

		public static void Reach(Player player, Vector2 grip, out float rotation, out int stretch)
		{
			int dir = player.direction;
			var local = grip - player.MountedCenter;
			local.X *= dir;
			var d = local - Shoulder;
			float dist = d.Length();
			stretch = 0;
			float best = float.MaxValue;
			for (int i = 0; i < Lengths.Length; i++)
			{
				float e = System.Math.Abs(System.MathF.Sqrt(Lengths[i] * Lengths[i] + 9f) - dist);
				if (e < best)
				{
					best = e;
					stretch = i;
				}
			}
			rotation = (System.MathF.Atan2(d.Y, d.X) - System.MathF.Atan2(3f, Lengths[stretch]) - MathHelper.PiOver2) * dir;
		}

		public static void ApplyArm(ref PlayerDrawSet info, float rotation, int stretch)
		{
			info.compositeFrontArmRotation = rotation;
			info.compFrontArmFrame = new Rectangle(7 * 40, stretch * 56, 40, 56);
			info.compShoulderOverFrontArm = true;
		}

		public static void Frame(Player player, float aim, out Vector2 forward, out Vector2 up)
		{
			forward = aim.ToRotationVector2();
			up = player.direction > 0 ? new Vector2(forward.Y, -forward.X) : new Vector2(-forward.Y, forward.X);
		}

		public static void Silhouette(SpriteBatch sb, Texture2D tex, Vector2 pos, Rectangle src, float rot, Vector2 pivot, float scale, SpriteEffects fx, float opacity)
		{
			var effect = FlashShader.Get(1f, Color.White, opacity);
			if (effect == null)
				return;
			sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, effect, Main.GameViewMatrix.TransformationMatrix);
			sb.Draw(tex, pos.Floor(), src, Color.White, rot, pivot, scale, fx, 0f);
			sb.End();
		}

		public static Vector2 Pivot(JuicyAnimation anim, Rectangle src)
		{
			var frame = anim.Frame;
			var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(src.Width, src.Height);
			return anim.Pivot / size * new Vector2(src.Width, src.Height);
		}
	}

	public class RecoilPlayer : ModPlayer
	{
		static readonly Vector2 Shoulder = new(-4f, -2f);
		const int PerCategory = 2;
		const int Pistol = 0, Auto = 1, Launcher = 2, Shotgun = 3, Rifle = 4;

		static readonly HashSet<int> Shotguns = new() { ItemID.Shotgun, ItemID.TacticalShotgun, ItemID.Boomstick, ItemID.OnyxBlaster, ItemID.QuadBarrelShotgun };
		static readonly HashSet<int> Rifles = new() { ItemID.Musket, ItemID.SniperRifle, ItemID.RedRyder };

		public static List<JuicyAnimation> Set;
		public static List<JuicyAnimation> Bow;

		int lastTime;
		int lastAnimation;
		int type;
		int variant;
		double start = double.NaN;
		double duration = 1.0;
		bool pending;
		bool drawn;
		Texture2D drawnTex;
		Vector2 drawnPos, drawnOrigin;
		Rectangle drawnSrc;
		float drawnRot, drawnScale;
		SpriteEffects drawnFx;

		public static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.RangedRecoil ?? true);

		public static bool Fits(Item item) => item != null && !item.IsAir && JuicyConfig.Animates(item) && item.useStyle == ItemUseStyleID.Shoot && !item.noUseGraphic
			&& item.DamageType.CountsAsClass(DamageClass.Ranged);

		public static bool IsBow(Item item) => item.useAmmo == AmmoID.Arrow || item.useAmmo == AmmoID.Stake;

		public static int Category(Item item)
		{
			if (item.useAmmo == AmmoID.Rocket)
				return Launcher;
			if (Shotguns.Contains(item.type))
				return Shotgun;
			if (Rifles.Contains(item.type))
				return Rifle;
			if (item.useAmmo != AmmoID.Bullet)
				return Pistol;
			if (item.useTime <= 8)
				return Auto;
			if (item.ModItem != null && item.useTime >= 30)
			{
				Main.instance.LoadItem(item.type);
				if (TextureAssets.Item[item.type].Value.Width >= 50)
					return Rifle;
			}
			return Pistol;
		}

		static int Variant(Item item, int category)
		{
			if (IsBow(item))
				return Main.rand.Next(Bow.Count);
			int v = category * PerCategory + Main.rand.Next(PerCategory);
			return v < Set.Count ? v : Main.rand.Next(PerCategory);
		}

		bool bow;
		int category;
		int flash;
		int nextType = -1, nextVariant, nextCategory;
		Vector2 flashOffset;
		float flashAngle, flashScale = 1f;
		float shellAt = -1f;

		JuicyAnimation Anim => bow ? Bow[System.Math.Min(variant, Bow.Count - 1)] : Set[System.Math.Min(variant, Set.Count - 1)];

		bool Holding => Enabled && Set is { Count: > 0 } && Bow is { Count: > 0 } && Player.itemAnimation > 0 && !Player.dead && Player.gravDir == 1f && Fits(Player.HeldItem);

		public const float StillTicks = 1f;

		float Lead => bow ? 0f : StillTicks;

		float Raw => pending && Player.HeldItem.type == type ? 0f : double.IsNaN(start) || Player.HeldItem.type != type ? Lead + Anim.Length : (float)MathHelper.Clamp((float)((FrameTime.GameClock - start) / duration), 0f, 1f) * (Lead + Anim.Length);

		float Tick => System.Math.Max(0f, Raw - Lead);

		bool Still => Holding && Raw < Lead;

		public bool Recoiling => Holding && Raw < Lead + Anim.Length;

		public override void PostUpdate()
		{
			if (Main.dedServ || Set == null || Bow == null)
				return;
			if (pending)
			{
				pending = false;
				start = FrameTime.GameClock;
			}
			int time = Player.itemTime, anim = Player.itemAnimation;
			if (anim > 0 && Fits(Player.HeldItem) && (time > lastTime || anim > lastAnimation))
			{
				type = Player.HeldItem.type;
				bow = IsBow(Player.HeldItem);
				Roll(Player.HeldItem);
				category = nextCategory;
				variant = nextVariant;
				nextType = -1;
				flash = MuzzleFlash.Random();
				float aim = Player.itemRotation + (Player.direction < 0 ? MathHelper.Pi : 0f);
				if (Anim.Muzzle.HasValue)
				{
					flashOffset = MuzzleAtStart(Player, Player.HeldItem, Anim, aim, out flashAngle, out flashScale) - Player.MountedCenter - new Vector2(0f, Player.gfxOffY);
				}
				shellAt = !bow && Shells && Player.HeldItem.useAmmo == AmmoID.Bullet ? ShellTime() : -1f;
				int interval = System.Math.Max(1, Player.itemTimeMax > 0 ? Player.itemTimeMax : Player.itemAnimationMax);
				duration = System.Math.Min(Lead + Anim.Length, interval) / 60.0;
				start = FrameTime.GameClock;
				pending = true;
			}
			lastTime = time;
			lastAnimation = anim;
			if (shellAt >= 0f && drawn && Holding && Tick >= shellAt)
			{
				Eject();
				shellAt = -1f;
			}
			Light();
		}

		static bool Shells => JuicyConfig.On && (JuicyConfig.Instance?.Shells ?? true);

		float ShellTime()
		{
			foreach (var e in Anim.Events)
				if (e.Name == "shell")
					return e.Start;
			return 0f;
		}

		void Eject()
		{
			var anim = Anim;
			var muzzle = anim.Muzzle ?? new Vector2(anim.Frame?.W ?? drawnSrc.Width, anim.Pivot.Y);
			var port = new Vector2(anim.Pivot.X + (muzzle.X - anim.Pivot.X) * 0.35f, muzzle.Y);
			var pos = SpriteWorld(port, out float forward);
			var tex = category == Shotgun ? ShellTextures.Shotgun : category == Rifle || category == Auto && type != ItemID.Uzi ? ShellTextures.Rifle : ShellTextures.Bullet;
			var back = -forward.ToRotationVector2();
			float power = 0.55f + System.MathF.Pow(Main.rand.NextFloat(), 1.6f) * 1.15f;
			var vel = (back * Main.rand.NextFloat(1f, 2f) + new Vector2(0f, -Main.rand.NextFloat(2.4f, 3.4f))) * power + Player.velocity * 0.5f;
			Content.NPCs.Gibs.Spawn(tex, pos, vel, Main.rand.NextFloat(-0.45f, 0.45f) * power, Player.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
		}

		void Grip(out Vector2 grip, out float rotation)
		{
			float aim = Player.itemRotation + (Player.direction < 0 ? MathHelper.Pi : 0f);
			if (Still)
			{
				HoldGrip(Player, Anim, aim, Vector2.Zero, 0f, out grip, out rotation);
				return;
			}
			var pose = Anim.Sample(Tick);
			HoldGrip(Player, Anim, aim, pose.Offset, pose.Rotation, out grip, out rotation);
		}

		public static void HoldGrip(Player player, JuicyAnimation anim, float aim, Vector2 offset, float extra, out Vector2 grip, out float rotation)
		{
			AimRig.Frame(player, aim, out var forward, out var up);
			var hold = anim.Hold;
			float x = hold.X + offset.X, y = hold.Y + offset.Y;
			grip = player.MountedCenter + new Vector2(Shoulder.X * player.direction, Shoulder.Y + player.gfxOffY) + forward * x - up * y;
			rotation = (MathHelper.ToRadians(hold.Z) + extra) * player.direction;
		}

		void Roll(Item item)
		{
			if (nextType == item.type)
				return;
			nextType = item.type;
			nextCategory = Category(item);
			nextVariant = Variant(item, nextCategory);
		}

		public JuicyAnimation NextAnim(Item item)
		{
			Roll(item);
			return IsBow(item) ? Bow[System.Math.Min(nextVariant, Bow.Count - 1)] : Set[System.Math.Min(nextVariant, Set.Count - 1)];
		}

		public static Vector2 MuzzleAtStart(Player player, Item item, JuicyAnimation anim, float aim, out float angle, out float scale)
		{
			HoldGrip(player, anim, aim, Vector2.Zero, 0f, out var grip, out float extra);
			int dir = player.direction;
			float rot = (dir > 0 ? aim : aim - MathHelper.Pi) + extra;
			Main.instance.LoadItem(item.type);
			var tex = TextureAssets.Item[item.type].Value;
			var src = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(tex) : tex.Bounds;
			var frame = anim.Frame;
			var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(src.Width, src.Height);
			var local = (anim.Muzzle ?? new Vector2(size.X, size.Y * 0.5f)) / size * new Vector2(src.Width, src.Height);
			var pivot = AimRig.Pivot(anim, src);
			if (dir < 0)
			{
				local.X = src.Width - local.X;
				pivot.X = src.Width - pivot.X;
			}
			scale = player.GetAdjustedItemScale(item);
			angle = rot + (dir < 0 ? MathHelper.Pi : 0f);
			return grip + ((local - pivot) * scale).RotatedBy(rot);
		}

		public static JuicyAnimation HoldAnim(Item item)
		{
			if (Set is not { Count: > 0 } || Bow is not { Count: > 0 })
				return null;
			if (IsBow(item))
				return Bow[0];
			int v = Category(item) * PerCategory;
			return Set[v < Set.Count ? v : 0];
		}

		public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
		{
			if (!Holding)
				return;
			Grip(out var grip, out _);
			AimRig.Reach(Player, grip - new Vector2(0f, Player.gfxOffY), out float arm, out int stretch);
			AimRig.ApplyArm(ref drawInfo, arm, stretch);
		}

		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.shadow == 0f)
				drawn = false;
			if (!Holding || drawInfo.shadow != 0f)
				return;
			if (pending)
			{
				pending = false;
				start = FrameTime.GameClock;
			}
			int held = Player.HeldItem.type;
			Main.instance.LoadItem(held);
			var tex = TextureAssets.Item[held].Value;
			Grip(out var grip, out float rot);
			var cache = drawInfo.DrawDataCache;
			int found = -1;
			for (int i = 0; i < cache.Count && found < 0; i++)
				if (cache[i].texture == tex)
					found = i;
			if (found < 0)
				return;
			var basePos = cache[found].position;
			var baseOrigin = cache[found].origin;
			var baseSrc = cache[found].sourceRect ?? tex.Bounds;
			var pivot = AimRig.Pivot(Anim, baseSrc);
			if ((cache[found].effect & SpriteEffects.FlipHorizontally) != 0)
				pivot.X = baseSrc.Width - pivot.X;
			if ((cache[found].effect & SpriteEffects.FlipVertically) != 0)
				pivot.Y = baseSrc.Height - pivot.Y;
			var pos = (grip - Main.screenPosition).Floor();
			for (int i = 0; i < cache.Count; i++)
			{
				var data = cache[i];
				if (data.position != basePos || data.origin != baseOrigin)
					continue;
				data.position = pos;
				data.origin = pivot;
				data.rotation += rot;
				cache[i] = data;
				if (data.texture != tex)
					continue;
				if (!drawn)
				{
					drawn = true;
					drawnTex = tex;
					drawnPos = data.position + Main.screenPosition;
					drawnSrc = data.sourceRect ?? tex.Bounds;
					drawnRot = data.rotation;
					drawnOrigin = data.origin;
					drawnScale = data.scale.X;
					drawnFx = data.effect;
				}
			}
		}

		bool Flashing => Still && Anim.Muzzle.HasValue && HasFlash(Anim);

		static bool HasFlash(JuicyAnimation anim)
		{
			foreach (var e in anim.Events)
				if (e.Name == "flash")
					return true;
			return false;
		}

		Vector2 FlashAt(out float angle)
		{
			if (drawn)
				return SpriteWorld(Anim.Muzzle.Value, out angle);
			angle = flashAngle;
			return Player.MountedCenter + flashOffset + new Vector2(0f, Player.gfxOffY);
		}

		Vector2 SpriteWorld(Vector2 point, out float forward)
		{
			var frame = Anim.Frame;
			var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(drawnSrc.Width, drawnSrc.Height);
			var local = point / size * new Vector2(drawnSrc.Width, drawnSrc.Height);
			bool flip = (drawnFx & SpriteEffects.FlipHorizontally) != 0;
			if (flip)
				local.X = drawnSrc.Width - local.X;
			if ((drawnFx & SpriteEffects.FlipVertically) != 0)
				local.Y = drawnSrc.Height - local.Y;
			forward = drawnRot + (flip ? MathHelper.Pi : 0f);
			return drawnPos + ((local - drawnOrigin) * drawnScale).RotatedBy(drawnRot);
		}

		public void Light()
		{
			if (!Flashing)
				return;
			Lighting.AddLight(FlashAt(out _), 1f, 0.75f, 0.35f);
		}

		public void DrawEffects(SpriteBatch sb)
		{
			if (!Flashing || MuzzleFlash.Get(flash) == null)
				return;
			var pos = FlashAt(out float angle);
			pos = BodyMotionPlayer.Warp(Player, pos, ref angle);
			var tex = MuzzleFlash.Get(flash);
			sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			sb.Draw(tex, (pos - Main.screenPosition).Floor(), null, Color.White, angle, new Vector2(0f, tex.Height / 2f), flashScale, SpriteEffects.None, 0f);
			sb.End();
		}
	}

	public class MuzzleShot : GlobalProjectile
	{
		const double Blend = 0.15;

		Vector2 offset;
		double born = double.NaN;
		Vector2 saved;
		bool moved;

		public override bool InstancePerEntity => true;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (Main.dedServ || source is not EntitySource_ItemUse_WithAmmo use || use.Player is not Player player || player.whoAmI != Main.myPlayer)
				return;
			var item = use.Item;
			if (!RecoilPlayer.Enabled || !RecoilPlayer.Fits(item) || player.gravDir != 1f || !player.TryGetModPlayer(out RecoilPlayer rp) || RecoilPlayer.Set == null || RecoilPlayer.Bow == null)
				return;
			var anim = rp.NextAnim(item);
			if (anim == null)
				return;
			float aim = (Main.MouseWorld - player.RotatedRelativePoint(player.MountedCenter)).ToRotation();
			var muzzle = RecoilPlayer.MuzzleAtStart(player, item, anim, aim, out _, out _);
			offset = muzzle - projectile.Center;
			born = FrameTime.GameClock;
		}

		public override bool PreDraw(Projectile projectile, ref Color lightColor)
		{
			moved = false;
			if (double.IsNaN(born))
				return true;
			double age = (FrameTime.GameClock - born) / Blend;
			if (age >= 1.0)
			{
				born = double.NaN;
				return true;
			}
			saved = projectile.position;
			projectile.position += offset * (float)(1.0 - age);
			moved = true;
			return true;
		}

		public override void PostDraw(Projectile projectile, Color lightColor)
		{
			if (!moved)
				return;
			projectile.position = saved;
			moved = false;
		}
	}

	public class ShellTextures : ModSystem
	{
		static ReLogic.Content.Asset<Texture2D> bullet, shotgun, rifle;

		public static Texture2D Bullet => bullet is { IsLoaded: true } ? bullet.Value : null;
		public static Texture2D Shotgun => shotgun is { IsLoaded: true } ? shotgun.Value : null;
		public static Texture2D Rifle => rifle is { IsLoaded: true } ? rifle.Value : null;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			bullet = Mod.Assets.Request<Texture2D>("Assets/Textures/Shell");
			shotgun = Mod.Assets.Request<Texture2D>("Assets/Textures/ShotgunShell");
			rifle = Mod.Assets.Request<Texture2D>("Assets/Textures/RifleShell");
		}

		public override void Unload()
		{
			bullet = null;
			shotgun = null;
			rifle = null;
		}
	}

	public class MuzzleFlash : ModSystem
	{
		const int Count = 3;

		static ReLogic.Content.Asset<Texture2D>[] assets;

		public static Texture2D Get(int index)
		{
			if (assets == null)
				return null;
			var a = assets[(index % Count + Count) % Count];
			return a is { IsLoaded: true } ? a.Value : null;
		}

		public static int Random() => Main.rand.Next(Count);

		public override void Load()
		{
			if (Main.dedServ)
				return;
			assets = new ReLogic.Content.Asset<Texture2D>[Count];
			for (int i = 0; i < Count; i++)
				assets[i] = Mod.Assets.Request<Texture2D>("Assets/Textures/MuzzleFlash_" + (i + 1));
		}

		public override void Unload() => assets = null;
	}

	public class SpearPlayer : ModPlayer
	{
		static readonly Vector2 Base = new(6f, -2f);
		const float BaseRotation = MathHelper.Pi * 0.75f;
		const int TrailSamples = 6;
		const float TrailStep = 0.4f;

		public static JuicyAnimation Anim;

		int lastAnimation;
		double start = double.NaN;
		double duration = 1.0;

		public static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.SpearThrust ?? true);

		public Projectile Spear
		{
			get
			{
				int i = Player.heldProj;
				if (i < 0 || i >= Main.maxProjectiles)
					return null;
				var p = Main.projectile[i];
				return p.active && p.owner == Player.whoAmI && p.aiStyle == ProjAIStyleID.Spear ? p : null;
			}
		}

		public bool Active => Enabled && Anim != null && !double.IsNaN(start) && Player.itemAnimation > 0 && !Player.dead && Player.gravDir == 1f && JuicyConfig.Animates(Player.HeldItem) && Spear != null;

		public override void PostUpdate()
		{
			if (Main.dedServ || Anim == null)
				return;
			int anim = Player.itemAnimation;
			if (anim > 0 && (lastAnimation <= 0 || anim > lastAnimation))
			{
				int max = System.Math.Max(1, Player.itemAnimationMax);
				duration = max / 60.0;
				start = FrameTime.GameClock - (max - anim) / 60.0;
			}
			lastAnimation = anim;
		}

		public float Tick
		{
			get
			{
				int max = System.Math.Max(1, Player.itemAnimationMax);
				float game = 1f - Player.itemAnimation / (float)max;
				float smooth = (float)((FrameTime.GameClock - start) / duration);
				return MathHelper.Clamp(MathHelper.Clamp(smooth, game, game + 1f / max), 0f, 1f) * Anim.Length;
			}
		}

		public void Sample(Projectile spear, float tick, out Vector2 grip, out float rotation)
		{
			var pose = Anim.Sample(tick);
			float aim = spear.velocity == Vector2.Zero ? (Player.direction > 0 ? 0f : MathHelper.Pi) : spear.velocity.ToRotation();
			AimRig.Frame(Player, aim, out var forward, out var up);
			grip = Player.MountedCenter + new Vector2(0f, Base.Y + Player.gfxOffY) + forward * (Base.X + pose.Offset.X) - up * pose.Offset.Y;
			rotation = aim + BaseRotation + pose.Rotation * Player.direction;
		}

		public static void Texture(Projectile spear, out Texture2D tex, out Rectangle src)
		{
			Main.instance.LoadProjectile(spear.type);
			tex = TextureAssets.Projectile[spear.type].Value;
			int frames = System.Math.Max(1, Main.projFrames[spear.type]);
			int h = tex.Height / frames;
			src = new Rectangle(0, h * System.Math.Clamp(spear.frame, 0, frames - 1), tex.Width, h);
		}

		public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
		{
			if (!Active)
				return;
			Sample(Spear, Tick, out var grip, out _);
			AimRig.Reach(Player, grip - new Vector2(0f, Player.gfxOffY), out float arm, out int stretch);
			AimRig.ApplyArm(ref drawInfo, arm, stretch);
		}

		public void DrawEffects(SpriteBatch sb)
		{
			var spear = Spear;
			Texture(spear, out var tex, out var src);
			var pivot = AimRig.Pivot(Anim, src);
			float tick = Tick;
			for (int i = TrailSamples; i >= 1; i--)
			{
				float t = tick - i * TrailStep;
				if (t < 0f || !Anim.EventActive("trail", t))
					continue;
				Sample(spear, t, out var g, out float r);
				g = BodyMotionPlayer.Warp(Player, g, ref r);
				AimRig.Silhouette(sb, tex, g - Main.screenPosition, src, r, pivot, spear.scale, SpriteEffects.None, 0.5f * (1f - i / (TrailSamples + 1f)));
			}
			if (Anim.EventActive("hit", tick))
			{
				Sample(spear, tick, out var g, out float r);
				g = BodyMotionPlayer.Warp(Player, g, ref r);
				AimRig.Silhouette(sb, tex, g - Main.screenPosition, src, r, pivot, spear.scale, SpriteEffects.None, 0.75f);
			}
		}
	}

	public class SpearDraw : GlobalProjectile
	{
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.aiStyle == ProjAIStyleID.Spear;

		public override bool PreDraw(Projectile projectile, ref Color lightColor)
		{
			if (Main.dedServ || projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
				return true;
			var player = Main.player[projectile.owner];
			if (!player.TryGetModPlayer(out SpearPlayer p) || !p.Active || p.Spear != projectile)
				return true;
			p.Sample(projectile, p.Tick, out var grip, out float rot);
			grip = BodyMotionPlayer.Warp(player, grip, ref rot);
			SpearPlayer.Texture(projectile, out var tex, out var src);
			Main.EntitySpriteDraw(tex, (grip - Main.screenPosition).Floor(), src, projectile.GetAlpha(lightColor), rot, AimRig.Pivot(SpearPlayer.Anim, src), projectile.scale, SpriteEffects.None);
			return false;
		}
	}

	public class AimedEffects : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;
			RecoilPlayer.Set = JuicyAnimationSet.Load(Mod, "Assets/Animations/ranged.json");
			RecoilPlayer.Bow = JuicyAnimationSet.Load(Mod, "Assets/Animations/bow.json");
			foreach (var a in RecoilPlayer.Set)
				a.Loop = false;
			foreach (var a in RecoilPlayer.Bow)
				a.Loop = false;
			SpearPlayer.Anim = JuicyAnimationSet.Load(Mod, "Assets/Animations/spear.json")[0];
			On_Main.DrawPlayers_AfterProjectiles += DrawAfterPlayers;
		}

		public override void Unload()
		{
			RecoilPlayer.Set = null;
			RecoilPlayer.Bow = null;
			SpearPlayer.Anim = null;
		}

		static void DrawAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
		{
			foreach (var player in Main.ActivePlayers)
				if (!player.outOfRange && player.TryGetModPlayer(out SpearPlayer s) && s.Active)
					s.DrawEffects(Main.spriteBatch);
			orig(self);
			foreach (var player in Main.ActivePlayers)
				if (!player.outOfRange && player.TryGetModPlayer(out RecoilPlayer r))
					r.DrawEffects(Main.spriteBatch);
		}
	}
}
