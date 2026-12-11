using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace JuicyMod.Common.Systems
{
	public class FlashShader : ModSystem
	{
		static Asset<Effect> effect;

		public override void Load()
		{
			if (!Main.dedServ)
				effect = Mod.Assets.Request<Effect>("Assets/Effects/Flash");
		}

		public override void Unload() => effect = null;

		public static Effect Get(float amount, Color color, float opacity = 1f)
		{
			if (effect is not { IsLoaded: true })
				return null;
			var e = effect.Value;
			e.Parameters["uFlash"].SetValue(MathHelper.Clamp(amount, 0f, 1f));
			e.Parameters["uFlashColor"].SetValue(color.ToVector3());
			e.Parameters["uOpacity"].SetValue(MathHelper.Clamp(opacity, 0f, 1f));
			return e;
		}
	}
}
