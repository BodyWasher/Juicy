using JuicyMod.Common.Configs;
using JuicyMod.Content.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class BlockShards : GlobalTile
	{
		const int PerTick = 48;
		const int Cut = 8;

		static uint tick;
		static int spawned;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.BlockShards ?? true);

		public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
		{
			if (fail || effectOnly || Main.dedServ || Main.gameMenu || WorldGen.gen || !Enabled)
				return;
			if (!Main.tileSolid[type] && !Main.tileSolidTop[type])
				return;
			if (tick != Main.GameUpdateCount)
			{
				tick = Main.GameUpdateCount;
				spawned = 0;
			}
			var tile = Main.tile[i, j];
			Main.instance.LoadTiles(type);
			Texture2D tex = TextureAssets.Tile[type].Value;
			if (tile.TileColor != 0)
				tex = Main.instance.TilePaintSystem.TryGetTileAndRequestIfNotReady(type, 0, tile.TileColor) ?? tex;
			if (tex == null)
				return;
			var origin = new Vector2(i * 16, j * 16);
			var center = origin + new Vector2(8f);
			float power = JuicyConfig.Strength;
			for (int y = 0; y < 16; y += Cut)
				for (int x = 0; x < 16; x += Cut)
				{
					if (spawned >= PerTick || Main.rand.NextFloat() > power)
						continue;
					var src = new Rectangle(tile.TileFrameX + x, tile.TileFrameY + y, Cut, Cut);
					if (!tex.Bounds.Contains(src))
						continue;
					var pos = origin + new Vector2(x + Cut * 0.5f, y + Cut * 0.5f);
					var outward = pos - center;
					var vel = outward * Main.rand.NextFloat(0.15f, 0.3f) + new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -Main.rand.NextFloat(1.4f, 2.6f));
					Gibs.Spawn(tex, src, pos, vel, Main.rand.NextFloat(-0.3f, 0.3f), SpriteEffects.None);
					spawned++;
				}
		}
	}
}
