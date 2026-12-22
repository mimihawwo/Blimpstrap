// Blimpstrap look: glow, contrast, colour and sharpness in one go. Five separate effects do the same and take several
// times as long, which matters here: the game and the shaders share one graphics card.
#include "ReShade.fxh"

uniform float Glow < ui_type = "slider"; ui_min = 0.0; ui_max = 2.0; ui_label = "Glow around lights"; > = 0.6;
uniform float GlowFrom < ui_type = "slider"; ui_min = 1.0; ui_max = 6.0; ui_label = "Only bright things glow"; > = 3.0;
uniform float Contrast < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Contrast"; > = 0.35;
uniform float Depth < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Clarity"; ui_tooltip = "Makes shapes stand out by darkening around them"; > = 0.35;
uniform float Colour < ui_type = "slider"; ui_min = -1.0; ui_max = 1.0; ui_label = "Colour"; > = 0.35;
uniform float Sharpness < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Sharpness"; > = 0.5;
uniform float Brightness < ui_type = "slider"; ui_min = 0.7; ui_max = 1.4; ui_label = "Brightness"; > = 1.0;
uniform float Warmth < ui_type = "slider"; ui_min = -1.0; ui_max = 1.0; ui_label = "Cold or warm"; > = 0.0;

// Where BlimpFloor found text and buttons of the game. They are no lamps, so they don't glow. Empty without BlimpFloor
namespace BlimpFloor
{
texture StillTex { Width = BUFFER_WIDTH / 4; Height = BUFFER_HEIGHT / 4; Format = RG16F; };
sampler StillMap { Texture = StillTex; };
}

namespace BlimpLook
{
// rgb: what glows, a: how bright the picture is
texture BrightTex { Width = BUFFER_WIDTH / 4; Height = BUFFER_HEIGHT / 4; Format = RGBA16F; MipLevels = 7; };
sampler Bright { Texture = BrightTex; };
texture GlowTex { Width = BUFFER_WIDTH / 4; Height = BUFFER_HEIGHT / 4; Format = RGBA16F; };
sampler GlowMap { Texture = GlowTex; };
sampler Linear { Texture = ReShade::BackBufferTex; SRGBTexture = true; };

static const float3 Grey = float3(0.299, 0.587, 0.114);

float4 BrightPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 sum = 0.0;
	float2 px = float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT);
	sum += tex2Dlod(Linear, float4(uv + px * float2(-1, -1), 0, 0)).rgb;
	sum += tex2Dlod(Linear, float4(uv + px * float2(1, -1), 0, 0)).rgb;
	sum += tex2Dlod(Linear, float4(uv + px * float2(-1, 1), 0, 0)).rgb;
	sum += tex2Dlod(Linear, float4(uv + px * float2(1, 1), 0, 0)).rgb;
	sum *= 0.25;
	float2 still = tex2Dlod(BlimpFloor::StillMap, float4(uv, 0, 0)).xy;
	return float4((1.0 - 0.85 * smoothstep(0.4, 0.8, still.x) * smoothstep(0.5, 0.9, still.y)) * sum * pow(max(max(sum.r, max(sum.g, sum.b)), 1e-5), GlowFrom - 1.0), sqrt(dot(sum, Grey)));
}

float4 GlowPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 sum = 0.0;
	float shape = 0.0;
	[loop] for (int level = 1; level <= 5; level++)
	{
		float2 step = exp2(level) * 4.0 * float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT);
		[loop] for (uint i = 0; i < 8; i++)
		{
			float2 way; sincos((i + level * 0.4) * 0.7854, way.y, way.x);
			float4 at = tex2Dlod(Bright, float4(uv + way * step * (0.6 + (i % 2) * 0.7), 0, level));
			sum += at.rgb;
			if (level == 3) shape += at.a;
		}
	}
	return float4(sum / 40.0, shape / 8.0);
}

float3 LookPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 c = tex2Dfetch(ReShade::BackBuffer, int2(pos.xy)).rgb;
	float3 n = tex2Dfetch(ReShade::BackBuffer, int2(pos.xy) + int2(0, -1)).rgb, s = tex2Dfetch(ReShade::BackBuffer, int2(pos.xy) + int2(0, 1)).rgb;
	float3 w = tex2Dfetch(ReShade::BackBuffer, int2(pos.xy) + int2(-1, 0)).rgb, e = tex2Dfetch(ReShade::BackBuffer, int2(pos.xy) + int2(1, 0)).rgb;
	float4 glow = tex2Dlod(GlowMap, float4(uv, 0, 0));

	// sharper, but never past the pixels next to it, so text gets no bright edges
	float3 low = min(c, min(min(n, s), min(w, e))), high = max(c, max(max(n, s), max(w, e)));
	c = clamp(c + (c - (n + s + w + e) * 0.25) * Sharpness, low, high);

	float light = dot(c, Grey), apart = light - glow.a;
	c *= 1.0 + clamp(apart, -0.25, 0.08) * Depth * 1.6 * (1.0 - light);

	c = saturate(c * Brightness);
	light = dot(c, Grey);
	float bent = lerp(light, light * light * (3.0 - 2.0 * light), Contrast);
	c *= bent / max(light, 1e-4);

	// strong colours are left as they are, pale ones get more
	light = dot(c, Grey);
	float most = max(c.r, max(c.g, c.b)), strong = (most - min(c.r, min(c.g, c.b))) / max(most, 1e-4);
	c = max(lerp(light.xxx, c, 1.0 + Colour * (1.0 - 0.5 * strong)), 0.0);

	c *= 1.0 + Warmth * float3(0.10, 0.01, -0.12);

	// light on light: it gets closer to white, never past it
	c = c * c;
	// a lamp glows, a big white button doesn't fog its own text
	float3 halo = glow.rgb / (1.0 + 3.0 * max(glow.r, max(glow.g, glow.b))) * smoothstep(0.75, 0.35, glow.a);
	c = 1.0 - (1.0 - saturate(c)) * exp(-halo * Glow);
	return sqrt(c) + (frac(52.98 * frac(dot(pos.xy, float2(0.06711, 0.00584)))) - 0.5) / 255.0; // no stripes in the dark
}

technique BlimpLook < ui_label = "Glow, contrast and colour (Blimpstrap)"; ui_tooltip = "One light effect instead of five heavy ones."; >
{
	pass { VertexShader = PostProcessVS; PixelShader = BrightPS; RenderTarget = BrightTex; }
	pass { VertexShader = PostProcessVS; PixelShader = GlowPS; RenderTarget = GlowTex; }
	pass { VertexShader = PostProcessVS; PixelShader = LookPS; }
}
}
