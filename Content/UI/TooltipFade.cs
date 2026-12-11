using System.Collections.ObjectModel;
using JuicyMod.Common.Configs;
using JuicyMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace JuicyMod.Content.UI
{
	public class TooltipFade : GlobalItem
	{
		const double Duration = 0.09;

		static Item last;
		static int lastType, lastStack, lastPrefix;
		static double since = double.NegativeInfinity, seen = double.NegativeInfinity;

		static bool Enabled => JuicyConfig.On && (JuicyConfig.Instance?.TooltipFade ?? true);

		static float Alpha
		{
			get
			{
				double t = (FrameTime.Now - since) / Duration;
				return t >= 1.0 ? 1f : (float)System.Math.Max(0.0, t);
			}
		}

		public override bool PreDrawTooltip(Item item, ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
		{
			if (!Enabled)
				return true;
			double now = FrameTime.Now;
			if (item != last && (item.type != lastType || item.stack != lastStack || item.prefix != lastPrefix) || now - seen > 0.1)
				since = now;
			last = item;
			lastType = item.type;
			lastStack = item.stack;
			lastPrefix = item.prefix;
			seen = now;
			return true;
		}

		public override bool PreDrawTooltipLine(Item item, DrawableTooltipLine line, ref int yOffset)
		{
			float a = Alpha;
			if (!Enabled || a >= 1f)
				return true;
			var color = (line.OverrideColor ?? line.Color) * a;
			ChatManager.DrawColorCodedStringWithShadow(Main.spriteBatch, line.Font, line.Text, new Vector2(line.X, line.Y), color, Color.Black * a, line.Rotation, line.Origin, line.BaseScale, line.MaxWidth, line.Spread);
			return false;
		}
	}
}
