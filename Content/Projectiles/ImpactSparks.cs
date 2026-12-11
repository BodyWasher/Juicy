using JuicyMod.Common.Configs;
using JuicyMod.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Projectiles
{
	public class ImpactSparks : GlobalProjectile
	{
		const float MinSpeed = 4f;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.ImpactSparks ?? true);

		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.aiStyle == ProjAIStyleID.Arrow;

		public override bool OnTileCollide(Projectile projectile, Vector2 oldVelocity)
		{
			if (Main.dedServ || !Enabled || projectile.arrow || oldVelocity.Length() < MinSpeed)
				return true;
			var normal = Vector2.Zero;
			if (projectile.velocity.X != oldVelocity.X)
				normal.X = -System.Math.Sign(oldVelocity.X);
			if (projectile.velocity.Y != oldVelocity.Y)
				normal.Y = -System.Math.Sign(oldVelocity.Y);
			if (normal == Vector2.Zero)
				normal = -oldVelocity;
			var hit = projectile.Center + Vector2.Normalize(oldVelocity) * (System.Math.Max(projectile.width, projectile.height) * 0.5f);
			int count = (int)(System.Math.Min(8f, 3f + oldVelocity.Length() * 0.4f) * JuicyConfig.Strength);
			Blood.Sparks(hit, normal * 0.6f - Vector2.Normalize(oldVelocity) * 0.15f + new Vector2(0f, -0.4f), count, 2.6f);
			return true;
		}
	}
}
