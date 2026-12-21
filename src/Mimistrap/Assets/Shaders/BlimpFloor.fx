// Blimpstrap floor reflections. Made for guessed depth, which is bumpy: the floor's direction is measured once for the
// whole picture, only surfaces facing that way are touched, and everything is reflected as if the floor were flat.
#include "ReShade.fxh"

uniform float Amount < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Strength"; > = 0.45;
uniform float Blur < ui_type = "slider"; ui_min = 0.0; ui_max = 6.0; ui_label = "Blur"; ui_tooltip = "0 is a mirror, more is a worn floor"; > = 1.6;
uniform float Flatness < ui_type = "slider"; ui_min = 0.70; ui_max = 0.99; ui_label = "How flat a surface must be"; > = 0.88;
uniform float FieldOfView < ui_type = "slider"; ui_min = 30.0; ui_max = 110.0; ui_label = "Field of view (vertical)"; > = 70.0;
uniform float HudBottom < ui_type = "slider"; ui_min = 0.0; ui_max = 0.3; ui_label = "Leave out the hotbar"; ui_tooltip = "Height of the area at the bottom centre that is never touched"; > = 0.09;
uniform bool ShowMask < ui_label = "Show what counts as floor"; > = false;

namespace BlimpFloor
{
#define W4 (BUFFER_WIDTH / 4)
#define H4 (BUFFER_HEIGHT / 4)
texture DepthTex { Width = W4; Height = H4; Format = R32F; };
sampler Depth { Texture = DepthTex; };
texture DepthSoftTex { Width = W4; Height = H4; Format = R32F; };
sampler DepthSoft { Texture = DepthSoftTex; };
texture NormalTex { Width = 256; Height = 256; Format = RGBA16F; MipLevels = 9; };
sampler Normal { Texture = NormalTex; };
texture HeightTex { Width = 256; Height = 256; Format = R32F; MipLevels = 9; };
sampler Height { Texture = HeightTex; };
texture FloorHeightTex { Width = 1; Height = 1; Format = R32F; };
sampler FloorHeight { Texture = FloorHeightTex; MinFilter = POINT; MagFilter = POINT; };
texture FloorTex { Width = 1; Height = 1; Format = RGBA16F; };
sampler Floor { Texture = FloorTex; MinFilter = POINT; MagFilter = POINT; };
texture FloorOldTex { Width = 1; Height = 1; Format = RGBA16F; };
sampler FloorOld { Texture = FloorOldTex; MinFilter = POINT; MagFilter = POINT; };
texture MaskTex { Width = W4; Height = H4; Format = R8; };
sampler Mask { Texture = MaskTex; };
texture MaskSoftTex { Width = W4; Height = H4; Format = R8; };
sampler MaskSoft { Texture = MaskSoftTex; };
texture HitTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; MipLevels = 7; };
sampler Hit { Texture = HitTex; };
sampler Color { Texture = ReShade::BackBufferTex; SRGBTexture = true; };

float2 Lens() { float t = tan(radians(FieldOfView) * 0.5); return float2(t * BUFFER_ASPECT_RATIO, t); }
// x right, y up, z into the screen
float3 Position(float2 uv, float z) { return float3((uv * 2.0 - 1.0) * float2(1.0, -1.0) * Lens() * z, z); }
float2 Screen(float3 p) { return p.xy / (p.z * Lens()) * float2(0.5, -0.5) + 0.5; }

float DepthPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	return max(ReShade::GetLinearizedDepth(uv), 1e-5);
}

// Smooths bumps but keeps edges: neighbours at another distance do not count
float DepthSoftPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float z = tex2Dlod(Depth, float4(uv, 0, 0)).x, sum = 0.0, weight = 0.0;
	[loop] for (int y = -3; y <= 3; y++)
		[loop] for (int x = -3; x <= 3; x++)
		{
			float s = 1.0 / tex2Dlod(Depth, float4(uv + float2(x, y) * 2.0 / float2(W4, H4), 0, 0)).x;
			float w = exp(-(x * x + y * y) * 0.12) * exp(-abs(s * z - 1.0) * 25.0);
			sum += s * w; weight += w; // 1/z is straight along a flat surface
		}
	return weight / sum;
}

float3 NormalAt(float2 uv)
{
	float2 s = 5.0 / float2(W4, H4);
	float3 l = Position(uv - float2(s.x, 0), tex2Dlod(DepthSoft, float4(uv - float2(s.x, 0), 0, 0)).x);
	float3 r = Position(uv + float2(s.x, 0), tex2Dlod(DepthSoft, float4(uv + float2(s.x, 0), 0, 0)).x);
	float3 u = Position(uv - float2(0, s.y), tex2Dlod(DepthSoft, float4(uv - float2(0, s.y), 0, 0)).x);
	float3 d = Position(uv + float2(0, s.y), tex2Dlod(DepthSoft, float4(uv + float2(0, s.y), 0, 0)).x);
	float3 n = cross(u - d, r - l);
	return n / max(length(n), 1e-12);
}

// Every surface that could be a floor votes for the direction of up
float4 NormalPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 n = NormalAt(uv);
	float vote = smoothstep(0.55, 0.85, n.y) * smoothstep(0.25, 0.6, uv.y) * (1.0 - smoothstep(0.25, 0.5, abs(n.x)));
	return float4(n * vote, vote);
}

float HeightPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 up = normalize(tex2Dlod(Normal, float4(0.5, 0.5, 0, 8)).xyz + float3(0.0, 1e-4, 0.0));
	return dot(Position(uv, tex2Dlod(DepthSoft, float4(uv, 0, 0)).x), up) * tex2Dlod(Normal, float4(uv, 0, 0)).w;
}
// How far the floor is below the camera, so tables, heads and shelves can be told from it
float FloorHeightPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	return tex2Dlod(Height, float4(0.5, 0.5, 0, 8)).x / max(tex2Dlod(Normal, float4(0.5, 0.5, 0, 8)).w, 1e-4);
}

float4 FloorPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float4 now = tex2Dlod(Normal, float4(0.5, 0.5, 0, 8));
	float sure = smoothstep(0.01, 0.05, now.w);
	float3 n = normalize(now.xyz + float3(0.0, 1e-4, 0.0));
	float4 old = tex2Dfetch(FloorOld, int2(0, 0));
	return dot(old.xyz, old.xyz) < 0.1 ? float4(n, sure) : lerp(old, float4(n, sure), 0.15);
}
float4 FloorOldPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dfetch(Floor, int2(0, 0)); }

float MaskPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float4 up = tex2Dfetch(Floor, int2(0, 0));
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	float flat_ = smoothstep(Flatness - 0.10, Flatness + 0.04, dot(NormalAt(uv), normalize(up.xyz)));
	float below = dot(Position(uv, z), normalize(up.xyz)) / min(tex2Dfetch(FloorHeight, int2(0, 0)).x, -1e-5);
	return flat_ * up.w * smoothstep(0.9, 0.5, z) * smoothstep(0.55, 0.75, below);
}

// Closes holes and softens the border, without crossing onto something nearer or farther
float MaskSoftPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x, sum = 0.0, weight = 0.0;
	[loop] for (int y = -4; y <= 4; y++)
		[loop] for (int x = -4; x <= 4; x++)
		{
			float4 at = float4(uv + float2(x, y) * 2.0 / float2(W4, H4), 0, 0);
			float w = exp(-(x * x + y * y) * 0.08) * exp(-abs(z / tex2Dlod(DepthSoft, at).x - 1.0) * 12.0);
			sum += tex2Dlod(Mask, at).x * w; weight += w;
		}
	return smoothstep(0.45, 0.9, sum / weight);
}

float4 HitPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	if (tex2Dlod(MaskSoft, float4(uv, 0, 0)).x < 0.01) return 0.0;
	float3 up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	float3 from = Position(uv, z), view = normalize(from), ray = reflect(view, up);
	float t = z * 0.04, last = 0.0;
	[loop] for (int i = 0; i < 48; i++)
	{
		float3 p = from + ray * t;
		float2 at = Screen(p);
		if (p.z <= 0.0 || any(at < 0.0) || any(at > 1.0)) return 0.0;
		float there = tex2Dlod(DepthSoft, float4(at, 0, 0)).x;
		if (p.z > there)
		{
			// far behind the thing in front: the ray passed it, so there is nothing to show here
			if (p.z - there > there * 0.25 + (t - last) * 1.5) { last = t; t *= 1.13; continue; }
			float a = last, b = t;
			[loop] for (int k = 0; k < 5; k++)
			{
				float m = (a + b) * 0.5;
				float3 q = from + ray * m;
				if (q.z > tex2Dlod(DepthSoft, float4(Screen(q), 0, 0)).x) b = m; else a = m;
			}
			at = Screen(from + ray * b);
			float2 edge = smoothstep(0.0, 0.12, at) * smoothstep(0.0, 0.12, 1.0 - at);
			// a floor does not reflect itself; what looks like that is a bump in the guess
			float self = 1.0 - tex2Dlod(MaskSoft, float4(at, 0, 0)).x;
			float sure = edge.x * edge.y * self;
			return float4(tex2Dlod(Color, float4(at, 0, 0)).rgb, 1.0) * sure;
		}
		last = t;
		t *= 1.13;
	}
	return 0.0;
}

float3 MixPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 color = tex2Dlod(Color, float4(uv, 0, 0)).rgb;
	float mask = tex2Dlod(MaskSoft, float4(uv, 0, 0)).x;
	if (ShowMask) return lerp(color * 0.3, float3(0.1, 0.5, 1.0), mask * 0.7);
	mask *= 1.0 - smoothstep(1.0 - HudBottom - 0.02, 1.0 - HudBottom, uv.y) * (1.0 - smoothstep(0.24, 0.27, abs(uv.x - 0.5)));

	float4 sum = 0.0;
	float weight = 0.0;
	float step = exp2(Blur) * BUFFER_RCP_HEIGHT * 2.0;
	[loop] for (int y = -2; y <= 2; y++)
		[loop] for (int x = -2; x <= 2; x++)
		{
			float w = exp(-(x * x + y * y) * 0.35);
			sum += tex2Dlod(Hit, float4(uv + float2(x / BUFFER_ASPECT_RATIO, y) * step, 0, max(Blur, 0.0))) * w;
			weight += w;
		}
	sum /= weight;
	float3 up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);
	float facing = saturate(dot(-normalize(Position(uv, 1.0)), up));
	float shine = lerp(0.35, 1.0, pow(1.0 - facing, 2.0));
	float amount = Amount * shine * mask;
	return color * (1.0 - amount * sum.a * 0.6) + sum.rgb * amount;
}

technique BlimpFloor < ui_label = "Floor reflections (Blimpstrap)"; ui_tooltip = "Soft reflections on floors only. Uses guessed depth."; >
{
	pass { VertexShader = PostProcessVS; PixelShader = DepthPS; RenderTarget = DepthTex; }
	pass { VertexShader = PostProcessVS; PixelShader = DepthSoftPS; RenderTarget = DepthSoftTex; }
	pass { VertexShader = PostProcessVS; PixelShader = NormalPS; RenderTarget = NormalTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HeightPS; RenderTarget = HeightTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorHeightPS; RenderTarget = FloorHeightTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorPS; RenderTarget = FloorTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorOldPS; RenderTarget = FloorOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MaskPS; RenderTarget = MaskTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MaskSoftPS; RenderTarget = MaskSoftTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HitPS; RenderTarget = HitTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MixPS; SRGBWriteEnable = true; }
}
}
