using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace JuicyMod.Content.UI
{
	public class HotbarFrame : ModSystem
	{
		const float Speed = 20f;
		const float MaxGlide = 4.5f;

		static readonly Vector2[] pos = new Vector2[10];
		static readonly float[] scale = new float[10];
		static int seen;
		static float glide = -1f;
		static bool drawing;
		static Asset<Texture2D> clear;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.HotbarFrame ?? true);

		public override void Load()
		{
			if (Main.dedServ)
				return;
			clear = ModContent.Request<Texture2D>("JuicyMod/Assets/Textures/ClearSlot", AssetRequestMode.ImmediateLoad);
			On_Main.GUIHotbarDrawInner += DrawInner;
			On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += DrawSlot;
		}

		public override void Unload() => clear = null;

		static void DrawInner(On_Main.orig_GUIHotbarDrawInner orig, Main self)
		{
			var p = Main.LocalPlayer;
			if (!Enabled || p == null || p.selectedItem < 0 || p.selectedItem >= 10 || Main.playerInventory)
			{
				glide = -1f;
				seen = 0;
				orig(self);
				return;
			}
			Advance(p.selectedItem);
			drawing = true;
			try
			{
				orig(self);
			}
			finally
			{
				drawing = false;
			}
		}

		static void Advance(int selected)
		{
			if (glide < 0f || seen != (1 << 10) - 1 || System.Math.Abs(selected - glide) > MaxGlide)
			{
				glide = selected;
				return;
			}
			glide += (selected - glide) * (1f - System.MathF.Exp(-Speed * FrameTime.Real));
			if (System.Math.Abs(selected - glide) < 0.01f)
				glide = selected;
		}

		static bool Covered(int slot, out int a, out int b, out float f)
		{
			a = (int)glide;
			b = System.Math.Min(9, a + 1);
			f = glide - a;
			return slot == a || f > 0.001f && slot == b;
		}

		static void DrawSlot(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			if (!drawing || context != ItemSlot.Context.HotbarItem || slot < 0 || slot >= 10 || clear == null)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			pos[slot] = position;
			scale[slot] = Main.inventoryScale;
			bool ready = seen == (1 << 10) - 1;
			seen |= 1 << slot;
			if (!ready || glide < 0f || !Covered(slot, out int a, out int b, out float f))
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			if (slot == a)
			{
				var back = TextureAssets.InventoryBack.Value;
				sb.Draw(back, pos[a], null, Main.inventoryBack, 0f, Vector2.Zero, scale[a], SpriteEffects.None, 0f);
				if (b != a && f > 0.001f)
					sb.Draw(back, pos[b], null, Main.inventoryBack, 0f, Vector2.Zero, scale[b], SpriteEffects.None, 0f);
				var at = Vector2.Lerp(pos[a], pos[b], f);
				float s = MathHelper.Lerp(scale[a], scale[b], f);
				sb.Draw(TextureAssets.InventoryBack14.Value, at, null, Main.inventoryBack, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
			}
			var saved = TextureAssets.InventoryBack;
			var saved14 = TextureAssets.InventoryBack14;
			TextureAssets.InventoryBack = clear;
			TextureAssets.InventoryBack14 = clear;
			try
			{
				orig(sb, inv, context, slot, position, lightColor);
			}
			finally
			{
				TextureAssets.InventoryBack = saved;
				TextureAssets.InventoryBack14 = saved14;
			}
		}
	}
}
