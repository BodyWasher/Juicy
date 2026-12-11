using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace JuicyMod.Content.UI
{
	public class DamageNumbers : ModSystem
	{
		static readonly Dictionary<int, double> started = new();
		static readonly List<int> hidden = new();
		static JuicyAnimation normal, crit;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var set = JuicyAnimationSet.Load(Mod, "Assets/Animations/damage_number.json");
			normal = set[0];
			crit = set.Count > 1 ? set[1] : set[0];
			On_CombatText.NewText_Rectangle_Color_string_bool_bool += NewText;
			On_Main.DrawPlayerChatBubbles += BeforeCombatText;
			On_Main.DrawItemTextPopups += AfterCombatText;
		}

		public override void Unload()
		{
			started.Clear();
			hidden.Clear();
			normal = crit = null;
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.DamageNumbers ?? true);

		static int NewText(On_CombatText.orig_NewText_Rectangle_Color_string_bool_bool orig, Rectangle location, Color color, string text, bool dramatic, bool dot)
		{
			int index = orig(location, color, text, dramatic, dot);
			if (index >= 0 && index < Main.combatText.Length && !Main.dedServ && IsNumber(text))
				started[index] = FrameTime.GameClock;
			return index;
		}

		static bool IsNumber(string text)
		{
			if (string.IsNullOrEmpty(text))
				return false;
			foreach (char c in text)
				if (!char.IsDigit(c))
					return false;
			return true;
		}

		static void BeforeCombatText(On_Main.orig_DrawPlayerChatBubbles orig, Main self)
		{
			orig(self);
			hidden.Clear();
			if (!Enabled || started.Count == 0)
				return;
			foreach (int i in started.Keys)
			{
				var t = Main.combatText[i];
				if (t.active)
				{
					t.active = false;
					hidden.Add(i);
				}
			}
		}

		static void AfterCombatText(On_Main.orig_DrawItemTextPopups orig, float scaleTarget)
		{
			if (hidden.Count > 0)
			{
				var sb = Main.spriteBatch;
				double now = FrameTime.GameClock;
				foreach (int i in hidden)
				{
					var t = Main.combatText[i];
					t.active = true;
					Draw(sb, t, (float)((now - started[i]) * 60.0));
				}
				hidden.Clear();
			}
			var gone = new List<int>();
			foreach (int i in started.Keys)
				if (!Main.combatText[i].active)
					gone.Add(i);
			foreach (int i in gone)
				started.Remove(i);
			orig(scaleTarget);
		}

		static void Draw(SpriteBatch sb, CombatText t, float tick)
		{
			var anim = t.crit ? crit : normal;
			var pose = anim.Sample(tick).Scaled(JuicyConfig.Strength);
			var font = FontAssets.CombatText[t.crit ? 1 : 0].Value;
			var origin = font.MeasureString(t.text) / 2f;
			var scale = pose.Scale * t.scale;
			float rotation = t.rotation + pose.Rotation;
			var pos = t.position - Main.screenPosition + origin * t.scale + pose.Offset;
			if (Main.player[Main.myPlayer].gravDir == -1f)
				pos.Y = Main.screenHeight - pos.Y;
			float alpha = t.alpha * pose.Alpha;
			var color = Color.Lerp(t.color, Color.White, pose.Flash) * alpha;
			var shadow = Color.Black * (0.5f * alpha);
			for (int k = 0; k < 4; k++)
			{
				var d = k switch { 0 => new Vector2(-1f, 0f), 1 => new Vector2(1f, 0f), 2 => new Vector2(0f, -1f), _ => new Vector2(0f, 1f) };
				sb.DrawString(font, t.text, pos + d, shadow, rotation, origin, scale, SpriteEffects.None, 0f);
			}
			sb.DrawString(font, t.text, pos, color, rotation, origin, scale, SpriteEffects.None, 0f);
		}
	}
}
