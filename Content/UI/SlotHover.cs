using System.Collections.Generic;
using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace JuicyMod.Content.UI
{
	public class SlotHover : ModSystem
	{
		class State
		{
			public bool Hover;
			public double Since;
			public float From = 1f;
			public float Current = 1f;
			public double Seen;
		}

		static readonly Dictionary<(int, int, int, int), State> states = new();
		static JuicyAnimation enter, leave;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var set = JuicyAnimationSet.Load(Mod, "Assets/Animations/slot_hover.json");
			enter = set[0];
			leave = set.Count > 1 ? set[1] : set[0];
			On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += Draw;
		}

		public override void Unload()
		{
			states.Clear();
			enter = leave = null;
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.SlotHover ?? true);

		static float Sample(JuicyAnimation anim, double seconds, float from)
		{
			float a0 = Scale(anim.Sample(0f)), a1 = Scale(anim.Sample(anim.Length));
			float v = Scale(anim.Sample((float)(seconds * 60.0)));
			if (System.MathF.Abs(a1 - a0) < 0.0001f)
				return v;
			float f = (v - a0) / (a1 - a0);
			return from + f * (a1 - from);
		}

		static float Scale(Pose p) => (p.Scale.X + p.Scale.Y) * 0.5f;

		static void Draw(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			if (!Enabled)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			double now = FrameTime.Now;
			float size = 52f * Main.inventoryScale;
			bool hover = new Rectangle((int)position.X, (int)position.Y, (int)size, (int)size).Contains(Main.mouseX, Main.mouseY);
			var key = (context, slot, (int)position.X, (int)position.Y);
			if (!states.TryGetValue(key, out var s))
				states[key] = s = new State { Since = double.NegativeInfinity };
			if (s.Hover != hover)
			{
				s.Hover = hover;
				s.Since = now;
				s.From = s.Current;
			}
			s.Seen = now;
			float strength = JuicyConfig.Strength;
			float raw = double.IsNegativeInfinity(s.Since) ? 1f : Sample(hover ? enter : leave, now - s.Since, s.From);
			s.Current = raw;
			float k = 1f + (raw - 1f) * strength;
			if (System.MathF.Abs(k - 1f) < 0.001f)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			float old = Main.inventoryScale;
			Main.inventoryScale = old * k;
			orig(sb, inv, context, slot, position - new Vector2(size * (k - 1f) * 0.5f), lightColor);
			Main.inventoryScale = old;
		}

		public override void PostUpdateEverything()
		{
			if (states.Count < 200)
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
