using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace JuicyMod.Common.Systems
{
	public readonly struct BatchState
	{
		const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;

		static readonly FieldInfo sortField = typeof(SpriteBatch).GetField("sortMode", Flags);
		static readonly FieldInfo blendField = typeof(SpriteBatch).GetField("blendState", Flags);
		static readonly FieldInfo samplerField = typeof(SpriteBatch).GetField("samplerState", Flags);
		static readonly FieldInfo depthField = typeof(SpriteBatch).GetField("depthStencilState", Flags);
		static readonly FieldInfo rasterField = typeof(SpriteBatch).GetField("rasterizerState", Flags);
		static readonly FieldInfo effectField = typeof(SpriteBatch).GetField("customEffect", Flags);
		static readonly FieldInfo matrixField = typeof(SpriteBatch).GetField("transformMatrix", Flags);

		public static bool Available => sortField != null && blendField != null && samplerField != null && depthField != null && rasterField != null && effectField != null && matrixField != null;

		public readonly SpriteSortMode Sort;
		public readonly BlendState Blend;
		public readonly SamplerState Sampler;
		public readonly DepthStencilState Depth;
		public readonly RasterizerState Raster;
		public readonly Effect Effect;
		public readonly Matrix Matrix;

		BatchState(SpriteBatch sb)
		{
			Sort = (SpriteSortMode)sortField.GetValue(sb);
			Blend = (BlendState)blendField.GetValue(sb);
			Sampler = (SamplerState)samplerField.GetValue(sb);
			Depth = (DepthStencilState)depthField.GetValue(sb);
			Raster = (RasterizerState)rasterField.GetValue(sb);
			Effect = (Effect)effectField.GetValue(sb);
			Matrix = (Matrix)matrixField.GetValue(sb);
		}

		public static BatchState Of(SpriteBatch sb) => new(sb);

		public void Begin(SpriteBatch sb, Effect effect) => sb.Begin(SpriteSortMode.Immediate, Blend, Sampler, Depth, Raster, effect, Matrix);

		public void Begin(SpriteBatch sb, Matrix? local = null) => sb.Begin(Sort, Blend, Sampler, Depth, Raster, Effect, local.HasValue ? local.Value * Matrix : Matrix);
	}
}
