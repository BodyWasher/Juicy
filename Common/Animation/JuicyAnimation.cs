using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Terraria.ModLoader;

namespace JuicyMod.Common.Animation
{
	public struct Pose
	{
		public Vector2 Offset;
		public float Rotation;
		public Vector2 Scale;
		public float Alpha;
		public float Flash;
		public int Frame;
		public float Arm;
		public int Stretch;

		public static Pose Identity => new() { Scale = Vector2.One, Alpha = 1f };

		public Pose Mirrored => this with { Offset = new Vector2(-Offset.X, Offset.Y), Rotation = -Rotation };

		public Pose Scaled(float s)
		{
			if (MathF.Abs(s - 1f) < 0.001f)
				return this;
			return new Pose
			{
				Offset = Offset * s,
				Rotation = Rotation * s,
				Scale = Vector2.One + (Scale - Vector2.One) * s,
				Alpha = 1f + (Alpha - 1f) * MathF.Min(s, 1f),
				Flash = Flash * s,
				Frame = Frame,
				Arm = Arm,
				Stretch = Stretch,
			};
		}
	}

	public class AnimationEvent
	{
		[JsonProperty("name")] public string Name = "";
		[JsonProperty("t")] public float Start;
		[JsonProperty("len")] public float Length = 1f;
	}

	public class AnimationKey
	{
		[JsonProperty("t")] public float Tick;
		[JsonProperty("x")] public float X;
		[JsonProperty("y")] public float Y;
		[JsonProperty("rot")] public float Rot;
		[JsonProperty("sx")] public float ScaleX = 1f;
		[JsonProperty("sy")] public float ScaleY = 1f;
		[JsonProperty("alpha")] public float Alpha = 1f;
		[JsonProperty("flash")] public float Flash;
		[JsonProperty("frame")] public int Frame;
		[JsonProperty("arm")] public float Arm;
		[JsonProperty("stretch")] public int Stretch;
		[JsonProperty("ease")] public string Ease = "linear";
	}

	public class FrameInfo
	{
		[JsonProperty("w")] public float W;
		[JsonProperty("h")] public float H;
	}

	public class JuicyAnimationSet
	{
		[JsonProperty("variants")] public List<JuicyAnimation> Variants = new();

		public static List<JuicyAnimation> Load(Mod mod, string path)
		{
			string json = Encoding.UTF8.GetString(mod.GetFileBytes(path));
			var set = JsonConvert.DeserializeObject<JuicyAnimationSet>(json);
			var list = new List<JuicyAnimation>();
			if (set?.Variants is { Count: > 0 })
				foreach (var v in set.Variants)
					list.Add(JuicyAnimation.Normalize(v));
			else
				list.Add(JuicyAnimation.Parse(json));
			return list;
		}
	}

	public class JuicyAnimation
	{
		[JsonProperty("name")] public string Name = "";
		[JsonProperty("length")] public float Length = 1f;
		[JsonProperty("loop")] public bool Loop;
		[JsonProperty("pivot")] public float[] PivotRaw = { 0f, 0f };
		[JsonProperty("keys")] public List<AnimationKey> Keys = new();
		[JsonProperty("events")] public List<AnimationEvent> Events = new();
		[JsonProperty("frame")] public FrameInfo Frame;
		[JsonProperty("muzzle")] public float[] MuzzleRaw;
		[JsonProperty("flip")] public bool Flip;
		[JsonProperty("hold")] public float[] HoldRaw;

		public Vector3 Hold => HoldRaw is { Length: >= 3 } ? new Vector3(HoldRaw[0], HoldRaw[1], HoldRaw[2]) : new Vector3(10f, 0f, 0f);

		[JsonIgnore] public Vector2 Pivot => PivotRaw is { Length: >= 2 } ? new Vector2(PivotRaw[0], PivotRaw[1]) : Vector2.Zero;

		[JsonIgnore] public Vector2? Muzzle => MuzzleRaw is { Length: >= 2 } ? new Vector2(MuzzleRaw[0], MuzzleRaw[1]) : null;

		[JsonIgnore] public float Duration => Length / 60f;

		public static JuicyAnimation Parse(string json)
		{
			return Normalize(JsonConvert.DeserializeObject<JuicyAnimation>(json));
		}

		public static JuicyAnimation Normalize(JuicyAnimation anim)
		{
			anim ??= new JuicyAnimation();
			anim.Keys.Sort((a, b) => a.Tick.CompareTo(b.Tick));
			if (anim.Keys.Count == 0)
				anim.Keys.Add(new AnimationKey());
			anim.Length = Math.Max(1, anim.Length);
			return anim;
		}

		public static JuicyAnimation Load(Mod mod, string path) => Parse(Encoding.UTF8.GetString(mod.GetFileBytes(path)));

		public float Wrap(float tick) => Loop ? ((tick % Length) + Length) % Length : Math.Clamp(tick, 0f, Length);

		public bool Finished(float tick) => !Loop && tick >= Length;

		public Pose Sample(float tick)
		{
			tick = Wrap(tick);
			var keys = Keys;
			if (tick <= keys[0].Tick)
				return ToPose(keys[0]);
			var last = keys[^1];
			if (tick >= last.Tick)
				return ToPose(last);
			int i = 0;
			while (i < keys.Count - 1 && keys[i + 1].Tick <= tick)
				i++;
			var a = keys[i];
			var b = keys[i + 1];
			float e = Ease.Get(a.Ease, (tick - a.Tick) / (b.Tick - a.Tick));
			return new Pose
			{
				Offset = new Vector2(MathHelper.Lerp(a.X, b.X, e), MathHelper.Lerp(a.Y, b.Y, e)),
				Rotation = MathHelper.ToRadians(MathHelper.Lerp(a.Rot, b.Rot, e)),
				Scale = new Vector2(MathHelper.Lerp(a.ScaleX, b.ScaleX, e), MathHelper.Lerp(a.ScaleY, b.ScaleY, e)),
				Alpha = MathHelper.Lerp(a.Alpha, b.Alpha, e),
				Flash = MathHelper.Lerp(a.Flash, b.Flash, e),
				Frame = e >= 1f ? b.Frame : a.Frame,
				Arm = MathHelper.ToRadians(MathHelper.Lerp(a.Arm, b.Arm, e)),
				Stretch = e >= 1f ? b.Stretch : a.Stretch,
			};
		}

		public bool EventActive(string name, float tick)
		{
			tick = Wrap(tick);
			foreach (var ev in Events)
				if (ev.Name == name && tick >= ev.Start && tick < ev.Start + ev.Length)
					return true;
			return false;
		}

		static Pose ToPose(AnimationKey k) => new()
		{
			Offset = new Vector2(k.X, k.Y),
			Rotation = MathHelper.ToRadians(k.Rot),
			Scale = new Vector2(k.ScaleX, k.ScaleY),
			Alpha = k.Alpha,
			Flash = k.Flash,
			Frame = k.Frame,
			Arm = MathHelper.ToRadians(k.Arm),
			Stretch = k.Stretch,
		};
	}
}
