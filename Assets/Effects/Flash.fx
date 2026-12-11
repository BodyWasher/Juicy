sampler uImage0 : register(s0);
float uFlash;
float3 uFlashColor;
float uOpacity;

float4 Flash(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
	float4 tex = tex2D(uImage0, uv) * color;
	tex.rgb = lerp(tex.rgb, uFlashColor * tex.a, uFlash);
	return tex * uOpacity;
}

technique Technique1
{
	pass Flash
	{
		PixelShader = compile ps_2_0 Flash();
	}
}
