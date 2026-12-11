using System;
using Microsoft.Xna.Framework;

namespace JuicyMod.Common.Animation
{
	public static class Smooth
	{
		public static float Damp(float current, float target, float rate, float dt) => MathHelper.Lerp(current, target, 1f - MathF.Exp(-rate * dt));

		public static Vector2 Damp(Vector2 current, Vector2 target, float rate, float dt) => Vector2.Lerp(current, target, 1f - MathF.Exp(-rate * dt));

		public static float DampAngle(float current, float target, float rate, float dt) => current + MathHelper.WrapAngle(target - current) * (1f - MathF.Exp(-rate * dt));

		public static float Toward(float current, float target, float speed, float dt)
		{
			float step = speed * dt;
			return MathF.Abs(target - current) <= step ? target : current + MathF.Sign(target - current) * step;
		}
	}
}
