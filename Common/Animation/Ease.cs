using System;

namespace JuicyMod.Common.Animation
{
	public static class Ease
	{
		public static float Linear(float t) => t;

		public static float InQuad(float t) => t * t;

		public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);

		public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) / 2f;

		public static float InCubic(float t) => t * t * t;

		public static float OutCubic(float t) => 1f - MathF.Pow(1f - t, 3f);

		public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;

		public static float OutBack(float t, float overshoot = 1.70158f)
		{
			float c3 = overshoot + 1f;
			float u = t - 1f;
			return 1f + c3 * u * u * u + overshoot * u * u;
		}

		public static float OutElastic(float t)
		{
			if (t <= 0f)
				return 0f;
			if (t >= 1f)
				return 1f;
			return MathF.Pow(2f, -10f * t) * MathF.Sin((t * 10f - 0.75f) * (2f * MathF.PI / 3f)) + 1f;
		}

		public static float OutBounce(float t)
		{
			const float n = 7.5625f;
			const float d = 2.75f;
			if (t < 1f / d)
				return n * t * t;
			if (t < 2f / d)
				return n * (t -= 1.5f / d) * t + 0.75f;
			if (t < 2.5f / d)
				return n * (t -= 2.25f / d) * t + 0.9375f;
			return n * (t -= 2.625f / d) * t + 0.984375f;
		}

		public static float Get(string name, float t) => name switch
		{
			"hold" => 0f,
			"inQuad" => InQuad(t),
			"outQuad" => OutQuad(t),
			"inOutQuad" => InOutQuad(t),
			"inCubic" => InCubic(t),
			"outCubic" => OutCubic(t),
			"inOutCubic" => InOutCubic(t),
			"outBack" => OutBack(t),
			"outElastic" => OutElastic(t),
			"outBounce" => OutBounce(t),
			_ => t,
		};
	}
}
