using JuicyMod.Common.Configs;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class DigPitch : ModSystem
	{
		const float Variance = 0.12f;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.DigPitch ?? true);

		public override void Load()
		{
			if (Main.dedServ)
				return;
			IL_WorldGen.KillTile_PlaySounds += Patch;
		}

		static float Pitch(float pitch) => Enabled ? pitch + Main.rand.NextFloat(-Variance, Variance) : pitch;

		static void Patch(ILContext il)
		{
			var c = new ILCursor(il);
			while (c.TryGotoNext(MoveType.After, i => i.MatchLdcR4(0f)))
			{
				if (c.Next != null && c.Next.OpCode == OpCodes.Call && c.Next.Operand is Mono.Cecil.MethodReference m && m.Name == nameof(SoundEngine.PlaySound) && m.DeclaringType.Name == nameof(SoundEngine)
					&& m.Parameters.Count == 6)
					c.EmitDelegate<System.Func<float, float>>(Pitch);
			}
		}
	}
}
