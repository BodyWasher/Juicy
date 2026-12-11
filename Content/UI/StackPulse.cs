using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace JuicyMod.Content.UI
{
	public class StackPulse : ModSystem
	{
		class State
		{
			public int Type;
			public int Stack;
			public JuicyAnimation Anim;
			public double Since;
			public double Seen;
		}

		static readonly Dictionary<(int, int, int, int), State> states = new();
		static JuicyAnimation up, down;
		static string pendingText;
		static Pose pending;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var set = JuicyAnimationSet.Load(Mod, "Assets/Animations/stack_count.json");
			up = set[0];
			down = set.Count > 1 ? set[1] : set[0];
			On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += Draw;
			On_ChatManager.DrawColorCodedStringWithShadow_SpriteBatch_DynamicSpriteFont_string_Vector2_Color_float_Vector2_Vector2_float_float += DrawText;
		}

		public override void Unload()
		{
			states.Clear();
			up = down = null;
			pendingText = null;
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.StackPulse ?? true);

		static void Draw(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			var item = inv[slot];
			if (!Enabled || item == null || item.IsAir)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			double now = FrameTime.Now;
			var key = (context, slot, (int)position.X, (int)position.Y);
			if (!states.TryGetValue(key, out var s))
				states[key] = s = new State { Type = item.type, Stack = item.stack };
			if (s.Type != item.type)
			{
				s.Type = item.type;
				s.Stack = item.stack;
				s.Anim = null;
			}
			else if (s.Stack != item.stack)
			{
				s.Anim = item.stack > s.Stack ? up : down;
				s.Since = now;
				s.Stack = item.stack;
			}
			s.Seen = now;
			if (s.Anim != null)
			{
				float tick = (float)((now - s.Since) * 60.0);
				if (tick >= s.Anim.Length)
					s.Anim = null;
				else
				{
					pending = s.Anim.Sample(tick).Scaled(JuicyConfig.Strength);
					pendingText = item.stack.ToString();
				}
			}
			orig(sb, inv, context, slot, position, lightColor);
			pendingText = null;
		}

		static Vector2 DrawText(On_ChatManager.orig_DrawColorCodedStringWithShadow_SpriteBatch_DynamicSpriteFont_string_Vector2_Color_float_Vector2_Vector2_float_float orig, SpriteBatch sb, DynamicSpriteFont font, string text, Vector2 position, Color baseColor, float rotation, Vector2 origin, Vector2 baseScale, float maxWidth, float spread)
		{
			if (pendingText == null || text != pendingText)
				return orig(sb, font, text, position, baseColor, rotation, origin, baseScale, maxWidth, spread);
			var p = pending;
			pendingText = null;
			var size = font.MeasureString(text) * baseScale;
			var center = position + size * 0.5f;
			var scale = baseScale * p.Scale;
			var pos = center - font.MeasureString(text) * scale * 0.5f + p.Offset * baseScale;
			var color = Color.Lerp(baseColor, Color.White, p.Flash) * p.Alpha;
			return orig(sb, font, text, pos, color, rotation + p.Rotation, origin, scale, maxWidth, spread);
		}

		public override void PostUpdateEverything()
		{
			if (states.Count < 300)
				return;
			double now = FrameTime.Now;
			var gone = new List<(int, int, int, int)>();
			foreach (var (k, s) in states)
				if (now - s.Seen > 2.0)
					gone.Add(k);
			foreach (var k in gone)
				states.Remove(k);
		}
	}
}
