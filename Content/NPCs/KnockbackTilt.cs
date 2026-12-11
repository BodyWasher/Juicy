using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.NPCs
{
	public class KnockbackTilt : GlobalNPC
	{
		const float PerSpeed = 0.06f;
		const float MaxTilt = 0.35f;
		const float Follow = 14f;
		const float Return = 9f;
		const int Grace = 4;

		float tilt;
		int flight = -1;
		float saved;
		bool applied;

		public override bool InstancePerEntity => true;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.KnockbackTilt ?? true);

		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
			lateInstantiation && !entity.boss && entity.aiStyle != NPCAIStyleID.Worm && entity.type != NPCID.TargetDummy && !NPCID.Sets.ProjectileNPC[entity.type];

		public override void HitEffect(NPC npc, NPC.HitInfo hit)
		{
			if (Main.dedServ || npc.life <= 0 || hit.Knockback <= 0f || npc.knockBackResist <= 0f || npc.realLife >= 0 || npc.noGravity)
				return;
			flight = 0;
		}

		public override void PostAI(NPC npc)
		{
			if (flight < 0)
				return;
			flight++;
			if (flight > Grace && npc.velocity.Y == 0f || flight > 120)
				flight = -1;
		}

		public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			applied = false;
			if (Main.dedServ)
				return true;
			float target = Enabled && flight >= 0 ? MathHelper.Clamp(-npc.velocity.X * PerSpeed, -MaxTilt, MaxTilt) * System.Math.Min(1f, JuicyConfig.Strength) : 0f;
			float rate = target != 0f ? Follow : Return;
			tilt += (target - tilt) * (1f - System.MathF.Exp(-rate * FrameTime.Real));
			if (System.Math.Abs(tilt) < 0.002f)
			{
				tilt = 0f;
				return true;
			}
			saved = npc.rotation;
			npc.rotation += tilt;
			applied = true;
			return true;
		}

		public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (!applied)
				return;
			npc.rotation = saved;
			applied = false;
		}
	}
}
