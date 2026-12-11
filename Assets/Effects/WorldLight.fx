sampler uImage0 : register(s0);
sampler uImage1 : register(s1);
sampler uImage2 : register(s2);
float2 uScreenPosition;
float2 uScreenResolution;
float uOpacity;

float2 viewOrigin;
float2 viewSize;
float2 maskOrigin;
float2 maskSize;
float2 sunUV;
float3 sunColor;
float rayStrength;
float haze;
float2 lightDir;
float glowAt;
float rayLength;
float bloom;
float vignette;
float3 grade;

float4 Light(float2 coords, const int taps)
{
	float4 src = tex2D(uImage0, coords);
	float2 world = viewOrigin + coords * viewSize;
	float4 m = tex2D(uImage2, (world + float2(0.0, 10.0) - maskOrigin) / maskSize);
	float4 sharp = tex2D(uImage1, (world - maskOrigin) / maskSize);
	float wallHere = saturate(m.g);
	float air = (1.0 - wallHere) * (1.0 - sharp.a);
	float indoor = wallHere * (1.0 - sharp.b);

	float2 delta = lightDir * (rayLength / taps);
	float2 pix = coords * uScreenResolution;
	float jitter = frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
	float2 uv = (world + delta * jitter - maskOrigin) / maskSize;
	float2 uvStep = delta / maskSize;

	float sum = 0.0, portalSum = 0.0, wsum = 0.0, vis = 1.0;
	float invTaps = 1.0 / taps;
	float wt = 1.0 - jitter * invTaps;
	[loop]
	for (int j = 0; j < taps; j++) {
		float2 b = step(0.0, uv) * step(uv, 1.0);
		float4 s = tex2D(uImage2, uv) * (b.x * b.y);
		float openSky = 1.0 - s.a;
		sum += openSky * wt;
		vis *= saturate(1.0 - s.b * 2.0);
		portalSum += vis * (1.0 - s.g) * openSky * wt;
		wsum += wt;
		wt -= invTaps;
		uv += uvStep;
	}
	float open = sum / wsum;
	float ray = saturate((open - 0.3) * 1.6);
	float portal = portalSum / wsum;
	float near = saturate(1.0 - length((coords - sunUV) * float2(1.0, 0.7)) * 0.8) * glowAt;

	float3 col = src.rgb;
	col *= 1.0 - (1.0 - ray) * air * 0.28 * saturate(rayStrength);
	float lum = dot(src.rgb, float3(0.3, 0.59, 0.11));
	float seen = saturate(lum * 3.0);
	col += sunColor * air * seen * (ray * ray * rayStrength * (0.06 + 0.2 * near) + haze * near * near * 0.1);
	col += sunColor * indoor * saturate(lum * 4.0) * portal * rayStrength * (0.18 + 0.18 * near);

	float2 px = 6.0 / viewSize * viewSize.x / 1920.0;
	float3 glow = 0.0;
	for (int k = 0; k < 24; k++) {
		float ring = floor(k / 8.0);
		float a = k * 0.785398 + ring * 0.2618;
		float3 c = tex2D(uImage0, coords + float2(cos(a), sin(a)) * px * (0.85 + ring * 0.85)).rgb;
		glow += c * saturate(dot(c, float3(0.3, 0.59, 0.11)) - 0.62) * (1.0 - ring * 0.3) * 0.38;
	}
	col += glow / 8.0 * bloom * 1.4 * (1.0 - smoothstep(0.35, 0.75, lum));

	col *= grade;
	float2 d = (coords - 0.5) * float2(1.0, 0.75);
	col *= 1.0 - vignette * saturate(dot(d, d) * 2.2);
	return float4(lerp(src.rgb, col, saturate(uOpacity)), src.a);
}

float4 High(float2 coords : TEXCOORD0) : COLOR0 { return Light(coords, 48); }
float4 Low(float2 coords : TEXCOORD0) : COLOR0 { return Light(coords, 28); }

technique Technique1
{
	pass High { PixelShader = compile ps_3_0 High(); }
	pass Low { PixelShader = compile ps_3_0 Low(); }
}
