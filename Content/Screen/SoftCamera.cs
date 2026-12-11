using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;

namespace JuicyMod.Content.Screen
{
	public class SoftCamera : ModSystem
	{
		const float MaxLag = 0.12f;
		const float Snap = 320f;

		static Vector2 camera, shake;
		static bool ready;
		static uint tick;

		public override void Load()
		{
			if (!Main.dedServ)
				On_CameraModifierStack.ApplyTo += ApplyTo;
		}

		static void ApplyTo(On_CameraModifierStack.orig_ApplyTo orig, CameraModifierStack self, ref Vector2 position)
		{
			var before = position;
			orig(self, ref position);
			shake = position - before;
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.SoftCamera ?? true);

		public override void OnWorldLoad() => ready = false;

		public override void ModifyScreenPosition()
		{
			var target = Main.screenPosition - shake;
			var offset = shake;
			shake = Vector2.Zero;
			float tau = MaxLag * (JuicyConfig.Instance?.SoftCameraStrength ?? 0.5f) * System.Math.Min(1f, JuicyConfig.Strength);
			var player = Main.LocalPlayer;
			if (!Enabled || Main.gameMenu || Main.mapFullscreen || tau <= 0.001f || player == null || player.dead || !ready || Vector2.Distance(camera, target) > Snap)
			{
				camera = target;
				ready = !Main.gameMenu;
				return;
			}
			if (Main.GameUpdateCount != tick)
			{
				tick = Main.GameUpdateCount;
				camera = target + (camera - target) * System.MathF.Exp(-1f / 60f / tau);
			}
			Main.screenPosition = (camera + offset).Floor();
		}
	}
}
