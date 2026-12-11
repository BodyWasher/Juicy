using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class HeldWeaponPlayer : ModPlayer
	{
		const float MaxTilt = 1.5f;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.HeldWeapon ?? true);

		public bool Active
		{
			get
			{
				if (!Enabled || Main.dedServ || Player.dead || Player.itemAnimation > 0 || Player.gravDir != 1f || Player.mount.Active || Player.pulley
					|| Player.sitting.isSitting || Player.sleeping.isSleeping || Player.frozen || Player.webbed || Player.stoned || Player.CCed)
					return false;
				var item = Player.HeldItem;
				return RecoilPlayer.Fits(item) && item.holdStyle == 0 && RecoilPlayer.HoldAnim(item) != null;
			}
		}

		float otherHead;

		void OtherHead()
		{
			float target = 0f;
			bool can = JuicyConfig.On && (JuicyConfig.Instance?.HeadLook ?? true) && !Player.dead && Player.gravDir == 1f && !Player.sleeping.isSleeping && Player.fullRotation == 0f;
			if (can && Player.itemAnimation > 0 && Player.HeldItem is { IsAir: false } item && item.useStyle == ItemUseStyleID.Shoot)
				target = MathHelper.Clamp(MathHelper.WrapAngle(Player.itemRotation), -HeldWeaponFacing.HeadLimit, HeldWeaponFacing.HeadLimit);
			otherHead += (target - otherHead) * (1f - System.MathF.Exp(-HeldWeaponFacing.HeadSpeed * FrameTime.Real));
			if (can && Player.headRotation == 0f && System.Math.Abs(otherHead) >= 0.001f)
				Player.headRotation = otherHead;
		}

		public float Aim()
		{
			int dir = Player.direction;
			if (Player.whoAmI != Main.myPlayer)
				return dir > 0 ? 0f : MathHelper.Pi;
			var d = Main.MouseWorld - Player.RotatedRelativePoint(Player.MountedCenter);
			float tilt = MathHelper.Clamp(System.MathF.Atan2(d.Y, System.Math.Abs(d.X)), -MaxTilt, MaxTilt);
			return dir > 0 ? tilt : MathHelper.Pi - tilt;
		}

		public void Pose(out Item item, out Vector2 grip, out float rotation, out JuicyAnimation anim)
		{
			item = Player.HeldItem;
			anim = RecoilPlayer.HoldAnim(item);
			float aim = Aim();
			RecoilPlayer.HoldGrip(Player, anim, aim, Vector2.Zero, 0f, out grip, out float extra);
			rotation = (Player.direction > 0 ? aim : aim - MathHelper.Pi) + extra;
		}

		public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
		{
			if (HeldWeaponFacing.HeadOn && Player.whoAmI == Main.myPlayer && Player.headRotation == 0f)
				Player.headRotation = HeldWeaponFacing.HeadAngle;
			else if (Player.whoAmI != Main.myPlayer && drawInfo.shadow == 0f)
				OtherHead();
			if (!Active || drawInfo.shadow != 0f)
				return;
			Pose(out _, out var grip, out _, out _);
			AimRig.Reach(Player, grip - new Vector2(0f, Player.gfxOffY), out float arm, out int stretch);
			AimRig.ApplyArm(ref drawInfo, arm, stretch);
		}
	}

	public class HeldWeaponFacing : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;
			On_LegacyPlayerRenderer.DrawPlayerFull += DrawPlayerFull;
		}

		public const float HeadLimit = 0.44f;
		public const float HeadSpeed = 14f;

		static float head;

		public static bool HeadOn { get; private set; }

		public static float HeadAngle => head;
		static bool headSet;
		static float savedHead;

		static bool HeadEnabled => JuicyConfig.On && (JuicyConfig.Instance?.HeadLook ?? true);

		static int Face()
		{
			headSet = false;
			if (Main.gameMenu || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers)
				return 0;
			var player = Main.LocalPlayer;
			if (player == null || !player.active)
				return 0;
			int dir = 0;
			if (player.TryGetModPlayer(out HeldWeaponPlayer p) && p.Active)
			{
				dir = player.direction;
				player.direction = Main.MouseWorld.X < player.Center.X ? -1 : 1;
			}
			Head(player);
			return dir;
		}

		static void Head(Player player)
		{
			float target = 0f;
			bool can = HeadEnabled && !player.dead && player.gravDir == 1f && !player.sleeping.isSleeping && player.fullRotation == 0f;
			if (can)
			{
				var d = Main.MouseWorld - (player.MountedCenter + new Vector2(0f, -10f));
				target = MathHelper.Clamp(System.MathF.Atan2(d.Y, System.Math.Abs(d.X)), -HeadLimit, HeadLimit) * player.direction;
			}
			head += (target - head) * (1f - System.MathF.Exp(-HeadSpeed * FrameTime.Real));
			HeadOn = can && System.Math.Abs(head) >= 0.001f;
			savedHead = player.headRotation;
			headSet = HeadOn;
		}

		static void Restore(int dir)
		{
			HeadOn = false;
			if (dir != 0)
				Main.LocalPlayer.direction = dir;
			if (headSet)
				Main.LocalPlayer.headRotation = savedHead;
			headSet = false;
		}

		static void DrawPlayerFull(On_LegacyPlayerRenderer.orig_DrawPlayerFull orig, LegacyPlayerRenderer self, Camera camera, Player drawPlayer)
		{
			if (drawPlayer == null || drawPlayer.whoAmI != Main.myPlayer || drawPlayer != Main.LocalPlayer)
			{
				float saved = drawPlayer?.headRotation ?? 0f;
				orig(self, camera, drawPlayer);
				if (drawPlayer != null)
					drawPlayer.headRotation = saved;
				return;
			}
			int dir = Face();
			try
			{
				orig(self, camera, drawPlayer);
			}
			finally
			{
				Restore(dir);
			}
		}
	}

	public class HeldWeaponLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => drawInfo.shadow == 0f && drawInfo.drawPlayer.TryGetModPlayer(out HeldWeaponPlayer p) && p.Active;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			var player = drawInfo.drawPlayer;
			player.GetModPlayer<HeldWeaponPlayer>().Pose(out var item, out var grip, out float rot, out var anim);
			Main.instance.LoadItem(item.type);
			var tex = TextureAssets.Item[item.type].Value;
			var src = Main.itemAnimations[item.type] != null ? Main.itemAnimations[item.type].GetFrame(tex) : tex.Bounds;
			var pivot = AimRig.Pivot(anim, src);
			var fx = Microsoft.Xna.Framework.Graphics.SpriteEffects.None;
			if (player.direction < 0)
			{
				fx = Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally;
				pivot.X = src.Width - pivot.X;
			}
			float scale = player.GetAdjustedItemScale(item);
			var light = Lighting.GetColor((int)(grip.X / 16f), (int)(grip.Y / 16f));
			var pos = (grip - Main.screenPosition).Floor();
			drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetAlpha(light), rot, pivot, scale, fx, 0));
			if (item.color != default)
				drawInfo.DrawDataCache.Add(new DrawData(tex, pos, src, item.GetColor(light), rot, pivot, scale, fx, 0));
			if (item.glowMask > 0 && item.glowMask < TextureAssets.GlowMask.Length)
				drawInfo.DrawDataCache.Add(new DrawData(TextureAssets.GlowMask[item.glowMask].Value, pos, src, new Color(250, 250, 250, item.alpha), rot, pivot, scale, fx, 0));
		}
	}
}
