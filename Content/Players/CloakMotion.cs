using System.Collections.Generic;
using JuicyMod.Common.Configs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace JuicyMod.Content.Players
{
	public class CloakMotionPlayer : ModPlayer
	{
		const int Links = 10;
		const float TopRow = 16f / 56f;
		const float Damping = 0.7f;

		public int Start = -1;

		readonly float[] angle = new float[Links];
		readonly float[] spin = new float[Links];
		float lastVx;
		bool settled = true;

		static bool On => JuicyConfig.On && (JuicyConfig.Instance?.CloakMotion ?? true);

		static float Along(int i) => (i + 1f) / Links;

		public override void PostUpdate()
		{
			if (Main.dedServ)
				return;
			var p = Player;
			if (!On || p.back <= 0 || p.dead)
			{
				Reset();
				return;
			}
			settled = false;
			float vx = p.velocity.X, vy = p.velocity.Y;
			float accel = MathHelper.Clamp(vx - lastVx, -3f, 3f);
			lastVx = vx;
			float k = JuicyConfig.Strength;
			float lift = MathHelper.Clamp(vy * 0.06f, 0f, 0.6f);
			for (int i = 0; i < Links; i++)
			{
				float t = Along(i);
				float limit = MathHelper.Lerp(0.1f, 0.95f, t) * System.Math.Min(1f, k);
				float target = vx * MathHelper.Lerp(0.015f, 0.085f, t) * k + p.direction * lift * t * k;
				target = MathHelper.Clamp(target, -limit, limit);
				float parent = i == 0 ? 0f : angle[i - 1];
				float follow = MathHelper.Lerp(0.5f, 0.22f, t);
				float pull = MathHelper.Lerp(0.3f, 0.06f, t);
				spin[i] += follow * (parent - angle[i]) + pull * (target - angle[i]) + accel * MathHelper.Lerp(0.008f, 0.05f, t) * k;
				spin[i] *= Damping;
				angle[i] = MathHelper.Clamp(angle[i] + spin[i], -limit, limit);
			}
		}

		void Reset()
		{
			if (settled)
				return;
			System.Array.Clear(angle);
			System.Array.Clear(spin);
			lastVx = Player.velocity.X;
			settled = true;
		}

		public void Split(ref PlayerDrawSet info, int from)
		{
			var p = info.drawPlayer;
			if (settled || p.gravDir != 1f || p.back <= 0 || p.back >= TextureAssets.AccBack.Length)
				return;
			var texture = TextureAssets.AccBack[p.back];
			if (texture == null || !texture.IsLoaded)
				return;
			var cache = info.DrawDataCache;
			var output = new List<DrawData>();
			for (int i = from; i < cache.Count; i++)
			{
				var d = cache[i];
				if (d.texture != texture.Value || !d.sourceRect.HasValue)
				{
					output.Add(d);
					continue;
				}
				Cut(d, d.sourceRect.Value, output);
			}
			cache.RemoveRange(from, cache.Count - from);
			cache.AddRange(output);
		}

		void Cut(DrawData d, Rectangle src, List<DrawData> output)
		{
			int top = (int)(src.Height * TopRow);
			float band = (src.Height - top) / (float)Links;
			var scale = d.scale;
			var head = d;
			head.sourceRect = new Rectangle(src.X, src.Y, src.Width, top);
			output.Add(head);
			var side = new Vector2(1f, 0f).RotatedBy(d.rotation);
			for (int i = 0; i < Links; i++)
			{
				int y0 = top + (int)(band * i), y1 = i == Links - 1 ? src.Height : top + (int)(band * (i + 1));
				if (y1 <= y0)
					continue;
				float depth = (y1 - top) * scale.Y;
				var strip = d;
				strip.sourceRect = new Rectangle(src.X, src.Y + y0, src.Width, y1 - y0);
				strip.position = d.position + (new Vector2(0f, y0) * scale.Y).RotatedBy(d.rotation) + side * (float)System.Math.Round(-System.Math.Sin(angle[i]) * depth);
				output.Add(strip);
			}
		}
	}

	public class CloakStartLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => !drawInfo.headOnlyRender;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.drawPlayer.TryGetModPlayer(out CloakMotionPlayer p))
				p.Start = drawInfo.DrawDataCache.Count;
		}
	}

	public class CloakEndLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.BackAcc);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) => !drawInfo.headOnlyRender;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			if (!drawInfo.drawPlayer.TryGetModPlayer(out CloakMotionPlayer p))
				return;
			int from = p.Start;
			p.Start = -1;
			if (from >= 0 && from < drawInfo.DrawDataCache.Count)
				p.Split(ref drawInfo, from);
		}
	}
}
