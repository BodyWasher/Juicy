using System.Linq;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class BodyMotionPlayer : ModPlayer
	{
		const int First = 7;
		const int Count = 13;
		const float FullSpeed = 3f;
		const float RunBlend = 12f;
		const float IdleBlend = 5f;

		const float FlightBlend = 14f;
		const float LandMin = 2.5f;
		const float LandFloor = 0.6f;
		const float AirTilt = 0.16f;
		const float AirTiltSpeed = 8f;
		const float AirTiltBlend = 9f;
		const float DashKick = 4f;
		const float DashMargin = 1.5f;
		const float DashRefSpeed = 15f;
		const float DashRefDistance = 160f;
		const float DashBlend = 16f;
		const int DashMaxTicks = 180;
		const int JumpFrame = 5;

		public static JuicyAnimation Run, Idle, Turn, Takeoff, Flight, Land, DashStart, DashRun, DashStop;
		static bool runArms, idleArms, flightArms, takeoffArms, landArms, dashArms;

		float phase, runWeight, idleWeight;
		double updated, turnStart = double.NaN, takeoffStart = double.NaN, landStart = double.NaN;
		float flightWeight, landPower, lastFall, airTilt;
		double dashStartAt = double.NaN, dashStopAt = double.NaN;
		bool dashing;
		int dashDir = 1, dashTicks, lastDashDelay, hurtTick = -10;
		float dashPeak, dashDistance, dashPower, dashStopPower, dashWeight, lastVx;
		bool wasGrounded = true;
		int airTicks;
		int lastDir;
		bool posed, armsOn, armed;
		Vector2 offset, scale = Vector2.One;
		float rotation, arm;

		bool warping;
		Vector2 warpFeet, warpOffset, warpScale;
		float warpRot;

		static bool RunOn => JuicyConfig.On && (JuicyConfig.Instance?.RunCycle ?? true);
		static bool IdleOn => JuicyConfig.On && (JuicyConfig.Instance?.IdleBreath ?? true);
		static bool TurnOn => JuicyConfig.On && (JuicyConfig.Instance?.TurnSquash ?? true);
		static bool JumpOn => JuicyConfig.On && (JuicyConfig.Instance?.JumpSquash ?? true);
		static bool AirTiltOn => JuicyConfig.On && (JuicyConfig.Instance?.AirTilt ?? true);
		static bool DashOn => JuicyConfig.On && (JuicyConfig.Instance?.DashMotion ?? true);

		public float ArmSway => armed ? arm : 0f;

		public static void LoadAnimations(Mod mod)
		{
			Run = JuicyAnimation.Load(mod, "Assets/Animations/run.json");
			Idle = JuicyAnimation.Load(mod, "Assets/Animations/idle.json");
			Turn = JuicyAnimation.Load(mod, "Assets/Animations/turn.json");
			runArms = Run.Keys.Any(k => k.Arm != 0f);
			idleArms = Idle.Keys.Any(k => k.Arm != 0f);
			var jump = JuicyAnimationSet.Load(mod, "Assets/Animations/jump.json");
			Takeoff = jump.Count > 0 ? jump[0] : null;
			Flight = jump.Count > 1 ? jump[1] : null;
			Land = jump.Count > 2 ? jump[2] : null;
			takeoffArms = Takeoff != null && Takeoff.Keys.Any(k => k.Arm != 0f);
			flightArms = Flight != null && Flight.Keys.Any(k => k.Arm != 0f);
			landArms = Land != null && Land.Keys.Any(k => k.Arm != 0f);
			var dash = JuicyAnimationSet.Load(mod, "Assets/Animations/dash.json");
			DashStart = dash.Count > 0 ? dash[0] : null;
			DashRun = dash.Count > 1 ? dash[1] : null;
			DashStop = dash.Count > 2 ? dash[2] : null;
			dashArms = dash.Any(a => a.Keys.Any(k => k.Arm != 0f));
		}

		public static void UnloadAnimations() => Run = Idle = Turn = Takeoff = Flight = Land = DashStart = DashRun = DashStop = null;

		public static Vector2 Warp(Player player, Vector2 world, ref float rot)
		{
			if (!player.TryGetModPlayer(out BodyMotionPlayer body) || !body.warping)
				return world;
			var local = world - body.warpFeet;
			local = new Vector2(local.X * body.warpScale.X, local.Y * body.warpScale.Y).RotatedBy(body.warpRot);
			rot += body.warpRot;
			return body.warpFeet + body.warpOffset + local;
		}

		bool Free
		{
			get
			{
				var p = Player;
				return !p.dead && !p.mount.Active && !p.pulley && p.grappling[0] < 0 && !p.sitting.isSitting && !p.sleeping.isSleeping && p.gravDir == 1f
					&& p.fullRotation == 0f && !p.frozen && !p.webbed && !p.stoned && !p.shimmering;
			}
		}

		int LegFrame => Player.legFrame.Height > 0 ? Player.legFrame.Y / Player.legFrame.Height : 0;

		bool Running => Free && Player.velocity.Y == 0f && System.Math.Abs(Player.velocity.X) >= 0.1f && LegFrame >= First && LegFrame < First + Count;

		bool Standing => Free && Player.velocity.Y == 0f && System.Math.Abs(Player.velocity.X) < 0.1f && LegFrame == 0 && Player.itemAnimation == 0;

		bool ArmsFree
		{
			get
			{
				var p = Player;
				if (p.itemAnimation > 0 || p.compositeFrontArm.enabled || p.compositeBackArm.enabled || p.heldProj >= 0)
					return false;
				if (!p.HeldItem.IsAir && p.HeldItem.holdStyle != 0)
					return false;
				return !(p.TryGetModPlayer(out HeldWeaponPlayer held) && held.Active);
			}
		}

		public override void PostUpdate()
		{
			if (Main.dedServ)
				return;
			updated = FrameTime.GameClock;
			bool grounded = Player.velocity.Y == 0f;
			if (Free && JumpOn)
			{
				if (wasGrounded && Player.velocity.Y < -1.5f && Takeoff != null)
					takeoffStart = FrameTime.GameClock;
				if (!wasGrounded && grounded && lastFall >= LandMin && Land != null)
				{
					landStart = FrameTime.GameClock;
					landPower = MathHelper.Lerp(LandFloor, 1f, MathHelper.Clamp((lastFall - LandMin) / 7.5f, 0f, 1f));
					takeoffStart = double.NaN;
				}
			}
			wasGrounded = grounded;
			airTicks = grounded ? 0 : airTicks + 1;
			lastFall = Player.velocity.Y;
			UpdateDash();
		}

		public override void OnHurt(Player.HurtInfo info) => hurtTick = (int)Main.GameUpdateCount;

		float RunLimit => System.Math.Max(Player.accRunSpeed, Player.maxRunSpeed);

		float DashFraction => dashPeak - RunLimit < 0.5f ? 0f : MathHelper.Clamp((System.Math.Abs(Player.velocity.X) - RunLimit) / (dashPeak - RunLimit), 0f, 1f);

		void UpdateDash()
		{
			float vx = Player.velocity.X, speed = System.Math.Abs(vx);
			bool local = Player.whoAmI == Main.myPlayer;
			int delay = local ? Player.dashDelay : 0;
			if (!DashOn || !Free)
				dashing = false;
			else if (!dashing)
			{
				bool vanilla = local && delay < 0 && lastDashDelay >= 0;
				bool kick = speed - System.Math.Abs(lastVx) > DashKick && speed > RunLimit + DashMargin && Main.GameUpdateCount - hurtTick > 2;
				if ((vanilla || kick) && speed > 0.5f)
				{
					dashing = true;
					dashDir = vx > 0f ? 1 : -1;
					dashPeak = speed;
					dashDistance = 0f;
					dashTicks = 0;
					dashPower = MathHelper.Clamp(speed / DashRefSpeed, 0.35f, 1f);
					dashStartAt = FrameTime.GameClock;
					dashStopAt = double.NaN;
				}
			}
			else
			{
				dashPeak = System.Math.Max(dashPeak, speed);
				dashDistance += speed;
				dashTicks++;
				bool reversed = vx * dashDir < 0f;
				bool slow = delay >= 0 && speed <= RunLimit + 0.5f;
				if (reversed || slow || dashTicks > DashMaxTicks)
				{
					dashing = false;
					dashStopPower = MathHelper.Clamp(dashPeak / DashRefSpeed, 0.35f, 1f) * MathHelper.Clamp(0.5f + dashDistance / DashRefDistance * 0.5f, 0.5f, 1f);
					dashStopAt = FrameTime.GameClock;
				}
			}
			if (Trailing())
				Player.armorEffectDrawShadow = true;
			if (dashing && ArmsFree && Player.bodyFrame.Height > 0)
				Player.bodyFrame.Y = Player.bodyFrame.Height * JumpFrame;
			lastVx = vx;
			lastDashDelay = delay;
		}

		bool Trailing()
		{
			if (!DashOn)
				return false;
			if (DashStart != null && !double.IsNaN(dashStartAt))
			{
				float tick = (float)((FrameTime.GameClock - dashStartAt) * 60.0);
				if (tick < DashStart.Length && DashStart.EventActive("trail", tick))
					return true;
			}
			if (dashing && DashRun != null && DashRun.EventActive("trail", (1f - DashFraction) * DashRun.Length))
				return true;
			if (DashStop != null && !double.IsNaN(dashStopAt))
			{
				float tick = (float)((FrameTime.GameClock - dashStopAt) * 60.0);
				if (tick < DashStop.Length && DashStop.EventActive("trail", tick))
					return true;
			}
			return false;
		}

		void Add(JuicyAnimation anim, float tick, float w, int dir, bool arms)
		{
			var pose = anim.Sample(tick);
			offset += new Vector2(pose.Offset.X * dir, pose.Offset.Y) * w;
			rotation += pose.Rotation * dir * w;
			scale *= Vector2.One + (pose.Scale - Vector2.One) * w;
			if (arms)
			{
				arm += pose.Arm * w;
				armed = true;
			}
		}

		bool OneShot(JuicyAnimation anim, ref double start, float w, int dir, bool arms) => OneShot(anim, ref start, w, dir, arms, JumpOn);

		bool OneShot(JuicyAnimation anim, ref double start, float w, int dir, bool arms, bool on)
		{
			if (double.IsNaN(start) || anim == null)
				return false;
			float tick = (float)((FrameTime.GameClock - start) * 60.0);
			if (tick >= anim.Length || !on)
			{
				start = double.NaN;
				return false;
			}
			Add(anim, tick, w, dir, arms);
			return true;
		}

		void Advance()
		{
			var p = Player;
			float dt = FrameTime.Real;
			bool running = RunOn && Run != null && Running;
			float runTarget = running ? MathHelper.Clamp(System.Math.Abs(p.velocity.X) / FullSpeed, 0f, 1f) : 0f;
			runWeight += (runTarget - runWeight) * (1f - System.MathF.Exp(-RunBlend * dt));
			if (running)
			{
				float since = (float)MathHelper.Clamp((float)((FrameTime.GameClock - updated) * 60.0), 0f, 1f);
				phase = (LegFrame - First + (float)(p.legFrameCounter / 8.0) + System.Math.Abs(p.velocity.X) * 1.3f / 8f * since) / Count;
			}
			float idleTarget = IdleOn && Idle != null && Standing ? 1f : 0f;
			idleWeight += (idleTarget - idleWeight) * (1f - System.MathF.Exp(-IdleBlend * dt));
			int dir = p.direction;
			if (lastDir != 0 && dir != lastDir && TurnOn && Turn != null && Free)
				turnStart = FrameTime.GameClock;
			lastDir = dir;

			bool flying = JumpOn && Flight != null && Free && airTicks > 2;
			flightWeight += ((flying ? 1f : 0f) - flightWeight) * (1f - System.MathF.Exp(-FlightBlend * dt));

			float tiltTarget = AirTiltOn && Free && airTicks > 1 ? MathHelper.Clamp(p.velocity.X / AirTiltSpeed, -1f, 1f) * AirTilt : 0f;
			airTilt += (tiltTarget - airTilt) * (1f - System.MathF.Exp(-AirTiltBlend * dt));

			float strength = JuicyConfig.Strength;
			offset = Vector2.Zero;
			scale = Vector2.One;
			rotation = System.Math.Abs(airTilt) > 0.0005f ? airTilt * System.Math.Min(1f, strength) : 0f;
			arm = 0f;
			armed = false;
			if (flightWeight > 0.01f && Flight != null)
				Add(Flight, MathHelper.Clamp((p.velocity.Y + 10f) / 20f, 0f, 1f) * Flight.Length, flightWeight * strength, dir, flightArms);
			OneShot(Takeoff, ref takeoffStart, strength, dir, takeoffArms);
			OneShot(Land, ref landStart, landPower * strength, dir, landArms);
			dashWeight += ((dashing && DashOn ? 1f : 0f) - dashWeight) * (1f - System.MathF.Exp(-DashBlend * dt));
			if (dashWeight > 0.01f && DashRun != null)
				Add(DashRun, (1f - DashFraction) * DashRun.Length, dashWeight * dashPower * strength, dashDir, dashArms);
			OneShot(DashStart, ref dashStartAt, dashPower * strength, dashDir, dashArms, DashOn);
			OneShot(DashStop, ref dashStopAt, dashStopPower * strength, dashDir, dashArms, DashOn);
			if (runWeight > 0.01f && Run != null)
			{
				float w = runWeight * strength;
				int move = p.velocity.X > 0.05f ? 1 : p.velocity.X < -0.05f ? -1 : dir;
				var pose = Run.Sample(phase * Run.Length);
				offset += new Vector2(pose.Offset.X * move, pose.Offset.Y) * w;
				rotation += pose.Rotation * move * w;
				scale *= Vector2.One + (pose.Scale - Vector2.One) * w;
				if (runArms && dashWeight < 0.5f)
				{
					arm += pose.Arm * w * (1f - dashWeight);
					armed = true;
				}
			}
			if (idleWeight > 0.01f && Idle != null)
			{
				float w = idleWeight * strength;
				var pose = Idle.Sample((float)(FrameTime.GameClock * 60.0));
				offset += new Vector2(pose.Offset.X * dir, pose.Offset.Y) * w;
				rotation += pose.Rotation * dir * w;
				scale *= Vector2.One + (pose.Scale - Vector2.One) * w;
				if (idleArms)
				{
					arm += pose.Arm * w;
					armed = true;
				}
			}
			if (!double.IsNaN(turnStart) && Turn != null)
			{
				float tick = (float)((FrameTime.GameClock - turnStart) * 60.0);
				if (tick >= Turn.Length || !TurnOn)
					turnStart = double.NaN;
				else
				{
					var pose = Turn.Sample(tick);
					float w = System.Math.Min(1f, strength);
					offset += new Vector2(pose.Offset.X * dir, pose.Offset.Y) * w;
					rotation += pose.Rotation * dir * w;
					scale *= Vector2.One + (pose.Scale - Vector2.One) * w;
				}
			}
			posed = offset != Vector2.Zero || rotation != 0f || scale != Vector2.One;
			armsOn = armed && ArmsFree;
		}

		public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
		{
			if (Main.dedServ || drawInfo.headOnlyRender)
				return;
			if (drawInfo.shadow == 0f)
				Advance();
			int dir = Player.direction;
			if (Player.TryGetModPlayer(out HeldItemPlayer held) && held.Active)
			{
				held.Arm(ArmSway, out float front, out int stretch);
				drawInfo.compositeFrontArmRotation = front;
				drawInfo.compFrontArmFrame = new Rectangle(7 * 40, stretch * 56, 40, 56);
				drawInfo.compShoulderOverFrontArm = true;
				if (armsOn)
				{
					drawInfo.compositeBackArmRotation = -arm * dir;
					drawInfo.compBackArmFrame = new Rectangle(8 * 40, 0, 40, 56);
				}
				return;
			}
			if (!armsOn)
				return;
			drawInfo.compositeFrontArmRotation = arm * dir;
			drawInfo.compFrontArmFrame = new Rectangle(7 * 40, 0, 40, 56);
			drawInfo.compShoulderOverFrontArm = true;
			drawInfo.compositeBackArmRotation = -arm * dir;
			drawInfo.compBackArmFrame = new Rectangle(8 * 40, 0, 40, 56);
		}

		public void Apply(ref PlayerDrawSet info)
		{
			if (info.shadow == 0f)
				warping = false;
			if (!posed)
				return;
			var p = info.drawPlayer;
			var feet = info.Position - Main.screenPosition + new Vector2(p.width * 0.5f, p.height);
			if (info.shadow == 0f)
			{
				warping = true;
				warpFeet = feet + Main.screenPosition;
				warpOffset = offset;
				warpRot = rotation;
				warpScale = scale;
			}
			var cache = info.DrawDataCache;
			for (int i = 0; i < cache.Count; i++)
			{
				var d = cache[i];
				var local = d.position - feet;
				local = new Vector2(local.X * scale.X, local.Y * scale.Y).RotatedBy(rotation);
				d.position = feet + offset + local;
				d.rotation += rotation;
				d.scale *= scale;
				cache[i] = d;
			}
		}
	}

	public class BodyMotionSystem : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;
			BodyMotionPlayer.LoadAnimations(Mod);
			On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += Render;
		}

		public override void Unload() => BodyMotionPlayer.UnloadAnimations();

		static void Render(On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig, ref PlayerDrawSet info)
		{
			if (info.drawPlayer != null && info.drawPlayer.active && !info.headOnlyRender && info.drawPlayer.TryGetModPlayer(out BodyMotionPlayer body))
				body.Apply(ref info);
			orig(ref info);
		}
	}
}
