using JuicyMod.Common.Animation;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Content.UI
{
	public class HeartShake : ModResourceOverlay
	{
		const float BigHit = 0.15f;
		const float Stagger = 0.6f;

		static JuicyAnimation hit, bigHit, heal;
		static JuicyAnimation current;
		static double since;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			var set = JuicyAnimationSet.Load(Mod, "Assets/Animations/heart.json");
			hit = set[0];
			bigHit = set.Count > 1 ? set[1] : set[0];
			heal = set.Count > 2 ? set[2] : null;
			On_Player.HealEffect += HealEffect;
		}

		public override void Unload()
		{
			hit = bigHit = heal = current = null;
		}

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.HeartShake ?? true);

		public static void Hurt(Player player, int damage)
		{
			if (!Enabled || player.whoAmI != Main.myPlayer)
				return;
			Play(damage >= player.statLifeMax2 * BigHit ? bigHit : hit);
		}

		static void HealEffect(On_Player.orig_HealEffect orig, Player self, int healAmount, bool broadcast)
		{
			orig(self, healAmount, broadcast);
			if (Enabled && heal != null && self.whoAmI == Main.myPlayer && healAmount > 0)
				Play(heal);
		}

		static void Play(JuicyAnimation anim)
		{
			current = anim;
			since = FrameTime.GameClock;
		}

		public override bool PreDrawResource(ResourceOverlayDrawContext context)
		{
			if (current == null || !Enabled)
				return true;
			var name = context.texture.Name;
			if (name == null || !(name.Contains("Heart") || name.Contains("HP")))
				return true;
			float tick = (float)((FrameTime.GameClock - since) * 60.0) - context.resourceNumber * Stagger;
			if (tick < 0f)
				return true;
			if (tick >= current.Length && context.resourceNumber == 0 && tick >= current.Length + 20 * Stagger)
			{
				current = null;
				return true;
			}
			if (tick >= current.Length)
				return true;
			var pose = current.Sample(tick).Scaled(JuicyConfig.Strength);
			var source = context.source ?? context.texture.Value.Bounds;
			var center = new Vector2(source.Width, source.Height) * 0.5f;
			var scale = context.scale * pose.Scale;
			var before = (center - context.origin) * context.scale;
			var after = ((center - context.origin) * scale).RotatedBy(context.rotation + pose.Rotation);
			context.position += before - after + pose.Offset;
			context.rotation += pose.Rotation;
			context.scale = scale;
			context.color = Color.Lerp(context.color, Color.White * (context.color.A / 255f), pose.Flash);
			context.Draw();
			return false;
		}
	}

	public class HeartShakePlayer : ModPlayer
	{
		public override void OnHurt(Player.HurtInfo info) => HeartShake.Hurt(Player, info.Damage);
	}
}
