using JuicyMod.Common.Configs;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.NPCs
{
	public class SoundVariety : GlobalNPC
	{
		const float Variance = 0.15f;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.SoundVariety ?? true);

		public override void SetDefaults(NPC npc)
		{
			if (Main.dedServ || !Enabled)
				return;
			if (npc.HitSound is { } hit && hit.PitchVariance < Variance)
				npc.HitSound = hit with { PitchVariance = Variance };
			if (npc.DeathSound is { } death && death.PitchVariance < Variance)
				npc.DeathSound = death with { PitchVariance = Variance };
		}
	}
}
