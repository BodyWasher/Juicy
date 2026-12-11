using System.Collections.Generic;
using JuicyMod.Common.Configs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class TorchFlicker : GlobalTile
	{
		const float Amount = 0.07f;

		static readonly HashSet<int> Flames = new()
		{
			TileID.Torches, TileID.Candles, TileID.Chandeliers, TileID.Jackolanterns, TileID.HangingLanterns, TileID.WaterCandle, TileID.Lamps,
			TileID.Candelabras, TileID.PlatinumCandelabra, TileID.PlatinumCandle, TileID.Campfire, TileID.PeaceCandle, TileID.Fireplace, TileID.ShadowCandle,
		};

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.TorchFlicker ?? true);

		public override void ModifyLight(int i, int j, int type, ref float r, ref float g, ref float b)
		{
			if (Main.dedServ || !Enabled || !Flames.Contains(type))
				return;
			float t = Main.GlobalTimeWrappedHourly;
			float phase = (uint)((i * 73856093) ^ (j * 19349663)) % 1000 * 0.0063f;
			float wave = System.MathF.Sin(t * 7.3f + phase) * 0.55f + System.MathF.Sin(t * 12.9f + phase * 1.7f) * 0.3f + System.MathF.Sin(t * 23.1f + phase * 2.3f) * 0.15f;
			float f = 1f + wave * Amount * System.Math.Min(1f, JuicyConfig.Strength);
			r *= f;
			g *= f;
			b *= f;
		}
	}
}
