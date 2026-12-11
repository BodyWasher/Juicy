using System;

namespace JuicyMod.Common.Animation
{
	public struct Spring
	{
		public float Value;
		public float Velocity;

		public void Kick(float impulse) => Velocity += impulse;

		public void Update(float target, float stiffness, float damping, float dt)
		{
			float steps = MathF.Ceiling(dt / (1f / 240f));
			float h = steps > 0 ? dt / steps : 0f;
			for (int i = 0; i < steps; i++)
			{
				Velocity += ((target - Value) * stiffness - Velocity * damping) * h;
				Value += Velocity * h;
			}
		}
	}
}
