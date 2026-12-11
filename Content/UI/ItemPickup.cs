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
	public class ItemPickup : ModSystem
	{
		static List<JuicyAnimation> set;
		const int EmptyGrace = 3;

		static int lastType, lastStack, heldType, emptyTicks = EmptyGrace;
		static double pickAt = double.NaN, dropAt = double.NaN;
		static (int, int, int, int) hovered, dropKey;
		static bool hoverSeen;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.ItemPickup ?? true);

		public override void Load()
		{
			if (Main.dedServ)
				return;
			set = JuicyAnimationSet.Load(Mod, "Assets/Animations/pickup.json");
			On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += Draw;
		}

		public override void Unload() => set = null;

		public override void UpdateUI(GameTime gameTime)
		{
			var mouse = Main.mouseItem;
			int type = mouse == null || mouse.IsAir ? 0 : mouse.type;
			int stack = type == 0 ? 0 : mouse.stack;
			if (Enabled && set != null)
			{
				if (type != 0 && (type != heldType || emptyTicks >= EmptyGrace))
					pickAt = FrameTime.Now;
				if (lastType != 0 && (type == 0 || type != lastType || stack < lastStack) && hoverSeen)
				{
					dropAt = FrameTime.Now;
					dropKey = hovered;
				}
			}
			lastType = type;
			lastStack = stack;
			hoverSeen = false;
			if (type == 0)
				emptyTicks++;
			else
			{
				emptyTicks = 0;
				heldType = type;
			}
		}

		static float TakeRotation()
		{
			if (!Enabled || set == null || set.Count == 0 || double.IsNaN(pickAt))
				return 0f;
			float tick = (float)((FrameTime.Now - pickAt) * 60.0);
			if (tick < 0f || tick >= set[0].Length)
				return 0f;
			return set[0].Sample(tick).Rotation * JuicyConfig.Strength;
		}

		static bool Sample(int variant, double since, out float scale, out Vector2 offset)
		{
			scale = 1f;
			offset = Vector2.Zero;
			if (set == null || variant >= set.Count || double.IsNaN(since))
				return false;
			var anim = set[variant];
			float tick = (float)(since * 60.0);
			if (tick >= anim.Length || tick < 0f)
				return false;
			var pose = anim.Sample(tick);
			float k = JuicyConfig.Strength;
			scale = 1f + ((pose.Scale.X + pose.Scale.Y) * 0.5f - 1f) * k;
			offset = pose.Offset * k * Main.inventoryScale;
			return true;
		}

		static void Draw(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			var tilt = context == ItemSlot.Context.MouseItem ? CursorItem.Transform(TakeRotation()) : null;
			if (!tilt.HasValue)
			{
				Pop(orig, sb, inv, context, slot, position, lightColor);
				return;
			}
			var state = BatchState.Of(sb);
			sb.End();
			state.Begin(sb, tilt);
			Pop(orig, sb, inv, context, slot, position, lightColor);
			sb.End();
			state.Begin(sb);
		}

		static void Pop(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			if (!Enabled || set == null)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			float size = 52f * Main.inventoryScale;
			var key = (context, slot, (int)position.X, (int)position.Y);
			bool active;
			float scale;
			Vector2 offset;
			if (context == ItemSlot.Context.MouseItem)
				active = Sample(0, FrameTime.Now - pickAt, out scale, out offset);
			else
			{
				if (new Rectangle((int)position.X, (int)position.Y, (int)size, (int)size).Contains(Main.mouseX, Main.mouseY))
				{
					hovered = key;
					hoverSeen = true;
				}
				active = key == dropKey ? Sample(1, FrameTime.Now - dropAt, out scale, out offset) : Sample(-1, double.NaN, out scale, out offset);
			}
			if (!active || System.MathF.Abs(scale - 1f) < 0.001f && offset == Vector2.Zero)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			float old = Main.inventoryScale;
			Main.inventoryScale = old * scale;
			orig(sb, inv, context, slot, position - new Vector2(size * (scale - 1f) * 0.5f) + offset, lightColor);
			Main.inventoryScale = old;
		}
	}
}
