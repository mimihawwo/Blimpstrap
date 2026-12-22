// Blimpstrap distance blur: what is in the middle of the picture stays sharp, what is far behind it gets soft, like in a film.
#include "ReShade.fxh"

uniform float Strength < ui_type = "slider"; ui_min = 0.0; ui_max = 2.0; ui_label = "Strength"; > = 0.8;
uniform float Behind < ui_type = "slider"; ui_min = 0.0; ui_max = 0.9; ui_label = "Sharp behind the middle"; ui_tooltip = "How far behind the middle things stay sharp"; > = 0.45;
uniform float Near < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Blur what is close too"; > = 0.0;

// Where BlimpFloor found text and buttons of the game. They stay sharp when both effects are on
namespace BlimpFloor
{
texture StillTex { Width = BUFFER_WIDTH / 4; Height = BUFFER_HEIGHT / 4; Format = RG16F; };
sampler StillMap { Texture = StillTex; };
}

namespace BlimpBlur
{
texture FocusTex { Width = 1; Height = 1; Format = R32F; };
sampler Focus { Texture = FocusTex; MinFilter = POINT; MagFilter = POINT; };
texture FocusOldTex { Width = 1; Height = 1; Format = R32F; };
sampler FocusOld { Texture = FocusOldTex; MinFilter = POINT; MagFilter = POINT; };
// rgb the picture, a how soft it has to be
texture HalfTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; };
sampler Half { Texture = HalfTex; };
texture SoftTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; };
sampler Soft { Texture = SoftTex; };
sampler Color { Texture = ReShade::BackBufferTex; SRGBTexture = true; };

// 1/distance of the middle. It follows slowly, like a camera, and somebody walking past does not change it at once
float FocusPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float now = 0.0, old = tex2Dfetch(FocusOld, int2(0, 0)).x;
	[loop] for (int y = 0; y < 5; y++)
		[loop] for (int x = 0; x < 5; x++)
			now += 1.0 / max(ReShade::GetLinearizedDepth(float2(0.42 + x * 0.04, 0.45 + y * 0.05)), 1e-4);
	now /= 25.0;
	return old <= 0.0 ? now : lerp(old, now, 0.04);
}
float FocusOldPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dfetch(Focus, int2(0, 0)).x; }

float SoftAt(float2 uv)
{
	float there = 1.0 / max(ReShade::GetLinearizedDepth(uv), 1e-4) / max(tex2Dfetch(Focus, int2(0, 0)).x, 1e-4);
	float2 still = tex2Dlod(BlimpFloor::StillMap, float4(uv, 0, 0)).xy;
	return max(smoothstep(1.0 - Behind, 0.0, there), smoothstep(1.6, 4.0, there) * Near) * (1.0 - smoothstep(0.4, 0.7, still.x) * smoothstep(0.85, 0.97, still.y));
}

float4 HalfPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	return float4(tex2Dlod(Color, float4(uv, 0, 0)).rgb, SoftAt(uv));
}

float4 SoftPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float4 here = tex2Dlod(Half, float4(uv, 0, 0));
	if (here.a < 0.02) return here;
	float size = Strength * 7.0 * BUFFER_HEIGHT / 1080.0 * here.a, weight = 1.0;
	float3 sum = here.rgb;
	[loop] for (int i = 0; i < 28; i++)
	{
		float2 way; sincos(i * 2.39996, way.y, way.x);
		float4 at = tex2Dlod(Half, float4(uv + way * sqrt((i + 0.5) / 28.0) * size * float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT) * 2.0, 0, 0));
		// sharp things do not bleed into the soft background; lamps count more, so they turn into discs
		float w = smoothstep(0.0, 0.5, at.a / here.a) * (1.0 + 3.0 * dot(at.rgb, 0.333));
		sum += at.rgb * w; weight += w;
	}
	return float4(sum / weight, here.a);
}

float3 MixPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	return lerp(tex2Dlod(Color, float4(uv, 0, 0)).rgb, tex2Dlod(Soft, float4(uv, 0, 0)).rgb, smoothstep(0.02, 0.3, SoftAt(uv) * min(Strength * 2.0, 1.0)));
}

technique BlimpBlur < ui_label = "Distance blur (Blimpstrap)"; ui_tooltip = "The middle stays sharp, what is far behind it gets soft."; >
{
	pass { VertexShader = PostProcessVS; PixelShader = FocusPS; RenderTarget = FocusTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FocusOldPS; RenderTarget = FocusOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HalfPS; RenderTarget = HalfTex; }
	pass { VertexShader = PostProcessVS; PixelShader = SoftPS; RenderTarget = SoftTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MixPS; SRGBWriteEnable = true; }
}
}
