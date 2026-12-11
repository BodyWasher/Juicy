using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace JuicyMod.Content.UI
{
	public class SlotAppear : ModSystem
	{
		const double Duration = 0.12;
		const double RowDelay = 0.02;
		const float From = 0.8f;
		const int MaxRow = 12;

		static double inventoryAt = double.NegativeInfinity, chestAt = double.NegativeInfinity;
		static bool wasOpen;
		static int lastChest = -1;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.SlotAppear ?? true);

		public override void Load()
		{
			if (!Main.dedServ)
				On_ItemSlot.Draw_SpriteBatch_ItemArray_int_int_Vector2_Color += Draw;
		}

		public override void UpdateUI(GameTime gameTime)
		{
			var p = Main.LocalPlayer;
			bool open = Main.playerInventory;
			if (open && !wasOpen)
				inventoryAt = FrameTime.Now;
			int chest = p?.chest ?? -1;
			if (open && chest != -1 && chest != lastChest)
				chestAt = FrameTime.Now;
			wasOpen = open;
			lastChest = open ? chest : -1;
		}

		static bool IsChest(int context) => context == ItemSlot.Context.ChestItem || context == ItemSlot.Context.BankItem;

		static bool IsInventory(int context) => context == ItemSlot.Context.InventoryItem || context == ItemSlot.Context.InventoryCoin || context == ItemSlot.Context.InventoryAmmo;

		static bool IsEquip(int context) => context switch
		{
			ItemSlot.Context.EquipArmor or ItemSlot.Context.EquipArmorVanity or ItemSlot.Context.EquipAccessory or ItemSlot.Context.EquipAccessoryVanity or ItemSlot.Context.EquipDye
				or ItemSlot.Context.EquipGrapple or ItemSlot.Context.EquipMount or ItemSlot.Context.EquipMinecart or ItemSlot.Context.EquipPet or ItemSlot.Context.EquipLight or ItemSlot.Context.EquipMiscDye
				or ItemSlot.Context.ModdedAccessorySlot or ItemSlot.Context.ModdedVanityAccessorySlot or ItemSlot.Context.ModdedDyeSlot or ItemSlot.Context.CraftingMaterial => true,
			_ => false
		};

		static float Scale(double since, int row)
		{
			double t = (since - row * RowDelay) / Duration;
			if (t >= 1.0)
				return 1f;
			if (t <= 0.0)
				return From;
			float u = (float)t - 1f;
			float back = 1f + 2.2f * u * u * u + 1.2f * u * u;
			return From + (1f - From) * back;
		}

		static void Draw(On_ItemSlot.orig_Draw_SpriteBatch_ItemArray_int_int_Vector2_Color orig, SpriteBatch sb, Item[] inv, int context, int slot, Vector2 position, Color lightColor)
		{
			double since = IsChest(context) ? FrameTime.Now - chestAt : IsInventory(context) || IsEquip(context) ? FrameTime.Now - inventoryAt : double.PositiveInfinity;
			if (!Enabled || since > Duration + MaxRow * RowDelay)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			int row = IsEquip(context) ? System.Math.Clamp((int)(position.Y / 48f), 0, MaxRow) : slot / 10;
			float k = 1f + (Scale(since, row) - 1f) * System.Math.Min(1f, JuicyConfig.Strength);
			if (System.Math.Abs(k - 1f) < 0.001f)
			{
				orig(sb, inv, context, slot, position, lightColor);
				return;
			}
			float size = 52f * Main.inventoryScale;
			float old = Main.inventoryScale;
			Main.inventoryScale = old * k;
			orig(sb, inv, context, slot, position + new Vector2(size * (1f - k) * 0.5f), lightColor);
			Main.inventoryScale = old;
		}
	}
}
