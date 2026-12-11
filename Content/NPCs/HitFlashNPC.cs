using System.Collections.Generic;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.NPCs
{
	public class HitFlashNPC : GlobalNPC
	{
		public const double Hold = 2.0 / 60.0;
		const double FreezeTime = 1.0 / 60.0;
		const double StrongFreeze = 3.0 / 60.0;
		const float StrongRatio = 0.2f;

		public static List<Common.Animation.JuicyAnimation> Squash;

		public override bool InstancePerEntity => true;

		double hitAt = double.NegativeInfinity;
		double freezeUntil;
		Vector2 frozenPosition;
		Rectangle frozenFrame;
		double squashAt = double.NaN;
		int squashVariant, squashDir = 1;
		float squashPower;

		public static float Fade => JuicyConfig.Instance?.HitFlashFade ?? 0.1f;

		public static float Curve(double since)
		{
			if (since < 0)
				return 0f;
			if (since <= Hold)
				return 1f;
			float u = 1f - (float)((since - Hold) / Fade);
			return u <= 0f ? 0f : u * u;
		}

		const float MoonLordBody = 0.3f;

		public float Amount(NPC npc) => Curve(FrameTime.GameClock - hitAt) * JuicyConfig.Strength * (npc.type == Terraria.ID.NPCID.MoonLordCore ? MoonLordBody : 1f);

		public bool Frozen => FrameTime.GameClock < freezeUntil;

		public override void HitEffect(NPC npc, NPC.HitInfo hit)
		{
			if (Main.dedServ || !JuicyConfig.On)
				return;
			var cfg = JuicyConfig.Instance;
			if (npc.life <= 0)
			{
				if (cfg?.KillFlash ?? true)
					KillGhosts.Add(npc);
				return;
			}
			ApplyHit(npc, hit);
		}

		public void ApplyHit(NPC npc, NPC.HitInfo hit)
		{
			if (Main.dedServ || !JuicyConfig.On)
				return;
			var cfg = JuicyConfig.Instance;
			if (cfg?.HitFlash ?? true)
				hitAt = FrameTime.GameClock;
			float ratio = hit.Damage / (float)System.Math.Max(1, npc.lifeMax);
			bool strong = hit.Crit || ratio >= StrongRatio;
			if ((cfg?.HitSquash ?? true) && Squash is { Count: > 0 } && npc.aiStyle != Terraria.ID.NPCAIStyleID.Worm && npc.realLife < 0)
			{
				squashAt = FrameTime.GameClock;
				squashVariant = strong && Squash.Count > 1 ? 1 : 0;
				squashDir = hit.HitDirection == 0 ? 1 : hit.HitDirection;
				squashPower = MathHelper.Clamp(0.5f + ratio * 4f, 0.5f, 1f) * (npc.boss ? 0.5f : 1f);
			}
			if (cfg?.HitFreeze ?? true)
			{
				freezeUntil = FrameTime.GameClock + (strong && (cfg?.HitStop ?? true) ? StrongFreeze : FreezeTime);
				frozenPosition = npc.position;
				frozenFrame = npc.frame;
			}
		}

		public bool SquashMatrix(NPC npc, out Matrix matrix)
		{
			matrix = Matrix.Identity;
			if (double.IsNaN(squashAt) || Squash == null)
				return false;
			var anim = Squash[System.Math.Min(squashVariant, Squash.Count - 1)];
			float tick = (float)((FrameTime.GameClock - squashAt) * 60.0);
			if (tick >= anim.Length)
			{
				squashAt = double.NaN;
				return false;
			}
			var pose = anim.Sample(tick);
			float w = squashPower * System.Math.Min(1f, JuicyConfig.Strength);
			var frame = anim.Frame;
			var size = frame != null && frame.W > 0 && frame.H > 0 ? new Vector2(frame.W, frame.H) : new Vector2(1f);
			var rel = anim.Pivot / size;
			var pivot = npc.position + new Vector2(npc.width * rel.X, npc.height * rel.Y + 2f) + new Vector2(0f, npc.gfxOffY) - Main.screenPosition;
			var scale = Vector2.One + (pose.Scale - Vector2.One) * w;
			var offset = new Vector2(pose.Offset.X * squashDir, pose.Offset.Y) * w;
			matrix = Matrix.CreateTranslation(-pivot.X, -pivot.Y, 0f) * Matrix.CreateScale(scale.X, scale.Y, 1f) * Matrix.CreateRotationZ(pose.Rotation * squashDir * w)
				* Matrix.CreateTranslation(pivot.X + offset.X, pivot.Y + offset.Y, 0f);
			return true;
		}

		public void ApplyFreeze(NPC npc, out Vector2 position, out Rectangle frame)
		{
			position = npc.position;
			frame = npc.frame;
			npc.position = frozenPosition;
			npc.frame = frozenFrame;
		}
	}

	public class KillGhosts : ModSystem
	{
		public const double Life = 18.0 / 60.0;
		public const double KillHold = 5.0 / 60.0;

		static readonly List<(NPC npc, double at, int index)> ghosts = new();

		public override void Load()
		{
			if (!Main.dedServ)
				HitFlashNPC.Squash = Common.Animation.JuicyAnimationSet.Load(Mod, "Assets/Animations/squash.json");
			On_Main.DrawNPC += DrawNPC;
			On_Main.DrawNPCs += DrawNPCs;
		}

		public override void Unload()
		{
			ghosts.Clear();
			HitFlashNPC.Squash = null;
		}

		public override void OnWorldUnload() => ghosts.Clear();

		public static void Add(NPC npc)
		{
			if (npc.Clone() is not NPC ghost)
				return;
			ghost.active = true;
			ghost.life = 1;
			ghosts.Add((ghost, FrameTime.GameClock, npc.whoAmI));
		}

		public static void Forget(NPC npc) => ghosts.RemoveAll(g => g.index == npc.whoAmI);

		public static readonly Color KillColor = new(255, 30, 30);

		public static float Opacity(double since) => since <= KillHold ? 1f : MathHelper.Clamp(1f - (float)((since - KillHold) / (Life - KillHold)), 0f, 1f);

		static void Restart(SpriteBatch sb, Effect effect, Matrix? local = null)
		{
			sb.End();
			var view = Main.GameViewMatrix.TransformationMatrix;
			sb.Begin(effect != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, effect, local.HasValue ? local.Value * view : view);
		}

		static void DrawNPC(On_Main.orig_DrawNPC orig, Main self, int index, bool behindTiles)
		{
			var npc = Main.npc[index];
			if (!npc.active || !npc.TryGetGlobalNPC(out HitFlashNPC flash))
			{
				orig(self, index, behindTiles);
				return;
			}
			bool frozen = flash.Frozen;
			Vector2 position = default;
			Rectangle frame = default;
			if (frozen)
				flash.ApplyFreeze(npc, out position, out frame);
			float amount = flash.Amount(npc);
			var effect = amount > 0.001f ? FlashShader.Get(amount, Color.White) : null;
			bool squashed = flash.SquashMatrix(npc, out var matrix);
			if (effect != null || squashed)
				Restart(Main.spriteBatch, effect, squashed ? matrix : null);
			orig(self, index, behindTiles);
			if (effect != null || squashed)
				Restart(Main.spriteBatch, null);
			if (frozen)
			{
				npc.position = position;
				npc.frame = frame;
			}
		}

		static void DrawNPCs(On_Main.orig_DrawNPCs orig, Main self, bool behindTiles)
		{
			orig(self, behindTiles);
			if (behindTiles || ghosts.Count == 0)
				return;
			var sb = Main.spriteBatch;
			double now = FrameTime.GameClock;
			ghosts.RemoveAll(g => now - g.at > Life);
			foreach (var (npc, at, _) in ghosts)
			{
				double since = now - at;
				var effect = FlashShader.Get(1f, KillColor, Opacity(since));
				if (effect == null)
					continue;
				Restart(sb, effect);
				Main.instance.DrawNPCDirect(sb, npc, npc.behindTiles, Main.screenPosition);
			}
			Restart(sb, null);
		}
	}
}
