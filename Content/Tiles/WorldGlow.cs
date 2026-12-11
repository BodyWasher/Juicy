using System.Collections.Generic;
using Microsoft.Xna.Framework;
using JuicyMod.Common.Configs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class WorldGlow : GlobalTile
	{
		public static bool WorldLightOurs => !ModLoader.HasMod("Starborn");

		static readonly Dictionary<int, (Vector3 Color, float Power, bool OpenOnly)> glow = new();

		static void Add(int type, Color c, float power, bool openOnly = true) => glow[type] = (c.ToVector3(), power, openOnly);

		public override void SetStaticDefaults() {
			glow.Clear();
			const float Ore = 0.12f, HardOre = 0.2f;
			Add(TileID.Copper, new Color(230, 120, 60), Ore);
			Add(TileID.Tin, new Color(190, 180, 140), Ore);
			Add(TileID.Iron, new Color(200, 170, 150), Ore);
			Add(TileID.Lead, new Color(130, 150, 190), Ore);
			Add(TileID.Silver, new Color(210, 220, 235), Ore);
			Add(TileID.Tungsten, new Color(120, 220, 140), Ore);
			Add(TileID.Gold, new Color(255, 215, 90), Ore);
			Add(TileID.Platinum, new Color(200, 220, 255), Ore);
			Add(TileID.Demonite, new Color(150, 110, 255), Ore);
			Add(TileID.Crimtane, new Color(255, 70, 70), Ore);
			Add(TileID.Cobalt, new Color(60, 140, 255), HardOre);
			Add(TileID.Palladium, new Color(255, 120, 80), HardOre);
			Add(TileID.Mythril, new Color(80, 230, 170), HardOre);
			Add(TileID.Orichalcum, new Color(255, 100, 220), HardOre);
			Add(TileID.Adamantite, new Color(255, 60, 90), HardOre);
			Add(TileID.Titanium, new Color(200, 215, 240), HardOre);
			Add(TileID.Chlorophyte, new Color(90, 255, 90), HardOre);
			Add(TileID.LunarOre, new Color(110, 255, 220), HardOre);
			Add(TileID.Meteorite, new Color(255, 110, 50), 0.22f);
			Add(TileID.Hellstone, new Color(255, 90, 40), 0.22f);
			Add(TileID.LifeCrystalBoulder, new Color(255, 60, 90), 0.25f);
			Add(TileID.Heart, new Color(255, 50, 80), 0.35f, false);
			Add(TileID.LifeFruit, new Color(255, 70, 90), 0.3f, false);
			Add(TileID.Containers, new Color(255, 245, 225), 0.08f, false);
			Add(TileID.Containers2, new Color(255, 245, 225), 0.08f, false);
			Add(TileID.JungleGrass, new Color(90, 200, 80), 0.05f);
			Add(TileID.CorruptGrass, new Color(150, 90, 230), 0.05f);
			Add(TileID.CrimsonGrass, new Color(230, 70, 70), 0.05f);
			foreach (int type in glow.Keys) Main.tileLighted[type] = true;
		}

		public override void ModifyLight(int i, int j, int type, ref float r, ref float g, ref float b) {
			if (!glow.TryGetValue(type, out var e)) return;
			var c = JuicyConfig.Instance;
			if (c == null || !JuicyConfig.On || !c.WorldGlow || !WorldLightOurs) return;
			if (e.OpenOnly && !Open(i, j)) return;
			Vector3 add = e.Color * e.Power * c.WorldGlowStrength;
			r += add.X;
			g += add.Y;
			b += add.Z;
		}

		static bool Open(int i, int j) {
			if (i < 4 || j < 4 || i >= Main.maxTilesX - 4 || j >= Main.maxTilesY - 4) return false;
			if (!(Air(i - 1, j) || Air(i + 1, j) || Air(i, j - 1) || Air(i, j + 1))) return false;
			int empty = 0;
			for (int x = i - 3; x <= i + 3; x++)
				for (int y = j - 3; y <= j + 3; y++)
					if (Air(x, y) && ++empty >= 12) return true;
			return false;
		}

		static bool Air(int i, int j) {
			Tile t = Main.tile[i, j];
			return !t.HasTile || t.IsActuated || !Main.tileSolid[t.TileType];
		}
	}

	public class HeroGlow : ModPlayer
	{
		public override void PostUpdate() {
			if (Main.dedServ || Player.whoAmI != Main.myPlayer || !WorldGlow.WorldLightOurs) return;
			var c = JuicyConfig.Instance;
			if (c == null || !JuicyConfig.On || !c.WorldGlow) return;
			Lighting.AddLight(Player.Center, new Vector3(0.16f, 0.15f, 0.2f) * c.WorldGlowStrength);
		}
	}
}
