using System;
using JuicyMod.Common.Configs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ModLoader;

namespace JuicyMod.Content.Tiles
{
	public class GrassSway : ModSystem
	{
		static Action<WindGrid, int, int, int, int> setWind;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.GrassSway ?? true);

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var m = typeof(WindGrid).GetMethod("SetWindTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
			if (m == null)
				return;
			setWind = m.CreateDelegate<Action<WindGrid, int, int, int, int>>();
			On_WindGrid.ScanPlayers += ScanPlayers;
		}

		public override void Unload() => setWind = null;

		static void ScanPlayers(On_WindGrid.orig_ScanPlayers orig, WindGrid self)
		{
			orig(self);
			if (!Enabled || setWind == null)
				return;
			var view = Utils.CenteredRectangle(Main.Camera.Center, Main.Camera.UnscaledSize);
			foreach (var npc in Main.ActiveNPCs)
			{
				var v = npc.velocity;
				if (v.X == 0f && v.Y == 0f || v.HasNaNs() || npc.noTileCollide && npc.noGravity || !view.Intersects(npc.Hitbox))
					continue;
				int dx = Math.Sign(v.X), dy = Math.Sign(v.Y);
				foreach (var p in Collision.GetTilesIn(npc.TopLeft, npc.BottomRight))
					setWind(self, p.X, p.Y, dx, dy);
			}
		}
	}
}
