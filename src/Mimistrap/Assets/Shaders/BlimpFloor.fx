// Blimpstrap floor reflections and corner shadows. Made for guessed depth, which is bumpy: the floor's direction is measured once for the
// whole picture, only surfaces facing that way are touched, and everything is reflected as if the floor were flat.
#include "ReShade.fxh"

uniform float Amount < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Strength"; > = 0.45;
uniform float Blur < ui_type = "slider"; ui_min = 0.0; ui_max = 6.0; ui_label = "Blur"; ui_tooltip = "0 is a mirror, more is a worn floor"; > = 1.6;
uniform float Bumps < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Texture in the shine"; ui_tooltip = "How much planks and carpet bend the reflection"; > = 0.35;
uniform float Shadows < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; ui_label = "Shadows in corners"; ui_tooltip = "Darkens where things meet"; > = 0.5;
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
// x floor or not, y light left in corners
texture MaskTex { Width = W4; Height = H4; Format = RG8; };
sampler Mask { Texture = MaskTex; };
texture MaskSoftTex { Width = W4; Height = H4; Format = RG8; };
sampler MaskSoft { Texture = MaskSoftTex; };
texture HitTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; MipLevels = 7; };
texture ShineTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; };
sampler Shine { Texture = ShineTex; };
sampler Hit { Texture = HitTex; };
texture RoomTex { Width = 256; Height = 128; Format = RGBA16F; MipLevels = 7; };
sampler Room { Texture = RoomTex; };
// Text and buttons of the game stay where they are while the camera moves. They are found that way, and not reflected
texture SeenTex { Width = W4; Height = H4; Format = R16F; };
sampler Seen { Texture = SeenTex; };
texture ChangeTex { Width = W4; Height = H4; Format = RG16F; MipLevels = 8; };
sampler Change { Texture = ChangeTex; };
// x stays where it is, y how sure that is
texture StillTex { Width = W4; Height = H4; Format = RG16F; };
sampler Still { Texture = StillTex; };
texture StillOldTex { Width = W4; Height = H4; Format = RG16F; };
sampler StillOld { Texture = StillOldTex; };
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

// How much light reaches a corner: what stands in front of the surface nearby takes some of it away
float Corners(float2 uv, float z)
{
	if (Shadows <= 0.0) return 1.0;
	float3 at = Position(uv, z), n = NormalAt(uv);
	n = dot(n, at) > 0.0 ? -n : n;
	float reach = 0.12, turn = frac(52.98 * frac(dot(uv * float2(W4, H4), float2(0.06711, 0.00584)))) * 6.283, dark = 0.0;
	[loop] for (int i = 0; i < 12; i++)
	{
		float2 way; sincos(turn + i * 2.4, way.y, way.x);
		float2 there = uv + way * sqrt((i + 0.5) / 12.0) * reach * float2(1.0 / BUFFER_ASPECT_RATIO, 1.0);
		float3 to = Position(there, tex2Dlod(DepthSoft, float4(there, 0, 0)).x) - at;
		float far_ = length(to) / z;
		dark += saturate(dot(n, to) / max(length(to), 1e-6) - 0.12) * smoothstep(0.35, 0.05, far_);
	}
	return saturate(1.0 - dark / 12.0 * 2.6);
}

float2 MaskPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float4 up = tex2Dfetch(Floor, int2(0, 0));
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	float flat_ = smoothstep(Flatness - 0.10, Flatness + 0.04, dot(NormalAt(uv), normalize(up.xyz)));
	float below = dot(Position(uv, z), normalize(up.xyz)) / min(tex2Dfetch(FloorHeight, int2(0, 0)).x, -1e-5);
	return float2(flat_ * up.w * smoothstep(0.9, 0.5, z) * smoothstep(0.55, 0.75, below), Corners(uv, z));
}

// Closes holes and softens the border, without crossing onto something nearer or farther
float2 MaskSoftPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x, weight = 0.0;
	float2 sum = 0.0;
	[loop] for (int y = -3; y <= 3; y++)
		[loop] for (int x = -3; x <= 3; x++)
		{
			float4 at = float4(uv + float2(x, y) * 2.5 / float2(W4, H4), 0, 0);
			float w = exp(-(x * x + y * y) * 0.13) * exp(-abs(z / tex2Dlod(DepthSoft, at).x - 1.0) * 12.0);
			sum += tex2Dlod(Mask, at).xy * w; weight += w;
		}
	sum /= weight;
	return float2(smoothstep(0.45, 0.9, sum.x), sum.y);
}

// x how much changed since the last picture, y how bright it is
float2 ChangePS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float now = dot(tex2Dlod(ReShade::BackBuffer, float4(uv, 0, 0)).rgb, float3(0.3, 0.6, 0.1));
	return float2(abs(now - tex2Dlod(Seen, float4(uv, 0, 0)).x), now);
}
float2 StillPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float all_ = 0.0;
	[loop] for (uint i = 0; i < 8; i++) all_ += tex2Dlod(Change, float4((i % 4 + 0.5) / 4.0, (i / 4 + 0.5) / 2.0, 0, 7)).x;
	float moving = smoothstep(0.003, 0.012, all_ / 8.0);
	float same = 1.0 - smoothstep(0.002, 0.008, tex2Dlod(Change, float4(uv, 0, 0)).x);
	return lerp(tex2Dlod(StillOld, float4(uv, 0, 0)).xy, float2(same, 1.0), moving * 0.1);
}
float2 StillOldPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dlod(Still, float4(uv, 0, 0)).xy; }
float SeenPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dlod(Change, float4(uv, 0, 0)).y; }

// 1 where the game itself is, 0 on its text and buttons and right next to them
float World(float2 uv)
{
	float2 s = 2.0 / float2(W4, H4);
	float still = max(tex2Dlod(Still, float4(uv, 0, 0)).x, max(
		max(tex2Dlod(Still, float4(uv + s * float2(1, 1), 0, 0)).x, tex2Dlod(Still, float4(uv + s * float2(-1, 1), 0, 0)).x),
		max(tex2Dlod(Still, float4(uv + s * float2(1, -1), 0, 0)).x, tex2Dlod(Still, float4(uv + s * float2(-1, -1), 0, 0)).x)));
	// before the camera has moved nobody knows: leave out the top middle, where games put their messages
	float guess = max(smoothstep(0.17, 0.24, abs(uv.x - 0.5)), smoothstep(0.30, 0.36, uv.y));
	return lerp(guess, smoothstep(0.7, 0.4, still), smoothstep(0.85, 0.97, tex2Dlod(Still, float4(uv, 0, 0)).y));
}

// The picture, small and soft, for reflections of things that are not in the picture
float4 RoomPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float4 sum = 0.0001;
	[loop] for (int y = 0; y < 4; y++)
		[loop] for (int x = 0; x < 4; x++)
		{
			float2 at = uv + (float2(x, y) - 1.5) / float2(1024, 512);
			sum += float4(tex2Dlod(Color, float4(at, 0, 0)).rgb, 1.0) * (0.02 + smoothstep(0.7, 0.4, tex2Dlod(Still, float4(at, 0, 0)).x));
		}
	return sum / 16.0;
}

// rgb: what the floor shows there. a: how far away it is, 0 to 1, so near things are sharper
float4 HitPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	float3 from = Position(uv, z), view = normalize(from), ray = reflect(view, up);
	// where the reflection would be if everything was far away. It changes smoothly, so there are no patches
	float2 away = Screen(float3(ray.xy, max(ray.z, 0.25)));
	float4 around = tex2Dlod(Room, float4(clamp(away, 0.08, 0.92), 0, 4));
	float3 room = around.rgb / around.a * 0.65; // softer and darker, or it looks like fog
	if (tex2Dlod(MaskSoft, float4(uv, 0, 0)).x < 0.01) return float4(room, 1.0);
	float t = z * 0.04, last = 0.0;
	[loop] for (int i = 0; i < 36; i++)
	{
		float3 p = from + ray * t;
		float2 at = Screen(p);
		if (p.z <= 0.0 || any(at < 0.0) || any(at > 1.0)) break;
		float there = tex2Dlod(DepthSoft, float4(at, 0, 0)).x;
		if (p.z > there)
		{
			// far behind the thing in front: the ray passed it, so there is nothing to show here
			if (p.z - there > there * 0.25 + (t - last) * 1.5) { last = t; t *= 1.17; continue; }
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
			float sure = edge.x * edge.y * self * World(at);
			return float4(lerp(room, tex2Dlod(Color, float4(at, 0, 0)).rgb, sure), lerp(1.0, saturate(b / (z * 1.5)), sure));
		}
		last = t;
		t *= 1.17;
	}
	return float4(room, 1.0);
}

// Sharp near the thing that is reflected, soft further away
float4 ShinePS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	if (tex2Dlod(MaskSoft, float4(uv, 0, 0)).x < 0.01) return tex2Dlod(Hit, float4(uv, 0, 0));
	float soft = max(Blur * lerp(0.45, 1.5, tex2Dlod(Hit, float4(uv, 0, 2)).a), 0.0), weight = 0.0;
	float2 step = exp2(soft) * BUFFER_RCP_HEIGHT * float2(1.0 / BUFFER_ASPECT_RATIO, 1.0);
	float3 sum = 0.0;
	[loop] for (int i = 0; i < 16; i++)
	{
		float2 way; sincos(i * 2.4, way.y, way.x);
		float far_ = (i + 0.5) / 16.0, w = exp(-far_ * 2.2);
		sum += tex2Dlod(Hit, float4(uv + way * sqrt(far_) * 5.0 * step, 0, soft)).rgb * w;
		weight += w;
	}
	return float4(sum / weight, 1.0);
}

float3 MixPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float3 color = tex2Dlod(Color, float4(uv, 0, 0)).rgb;
	float2 mask = tex2Dlod(MaskSoft, float4(uv, 0, 0)).xy;
	if (ShowMask) return lerp(color * 0.3, float3(0.1, 0.5, 1.0), mask.x * 0.7) * mask.y;
	float hud = 1.0 - smoothstep(1.0 - HudBottom - 0.02, 1.0 - HudBottom, uv.y) * (1.0 - smoothstep(0.24, 0.27, abs(uv.x - 0.5)));

	float3 grey = float3(0.3, 0.6, 0.1);
	float here = dot(color, grey);
	// lamps and white text stay bright in a corner
	color *= lerp(1.0, mask.y, Shadows * hud * (1.0 - smoothstep(0.25, 0.7, here)));
	if (mask.x < 0.01) return color;

	// light and dark lines of the surface act as small bumps
	float2 px = float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT) * 1.5;
	float2 bump = float2(dot(tex2Dlod(Color, float4(uv + float2(px.x, 0), 0, 0)).rgb - tex2Dlod(Color, float4(uv - float2(px.x, 0), 0, 0)).rgb, grey),
		dot(tex2Dlod(Color, float4(uv + float2(0, px.y), 0, 0)).rgb - tex2Dlod(Color, float4(uv - float2(0, px.y), 0, 0)).rgb, grey)) / (here + 0.02);
	float3 shown = tex2Dlod(Shine, float4(uv + clamp(bump, -1.0, 1.0) * Bumps * float2(0.006, 0.012), 0, 0)).rgb;

	float3 up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);
	float facing = saturate(dot(-normalize(Position(uv, 1.0)), up));
	float amount = Amount * lerp(0.35, 1.0, pow(1.0 - facing, 2.0)) * mask.x * hud;
	return color * (1.0 - amount * 0.55) + shown * amount;
}

technique BlimpFloor < ui_label = "Floor reflections (Blimpstrap)"; ui_tooltip = "Reflections on floors and shadows in corners. Made for guessed depth."; >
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
	pass { VertexShader = PostProcessVS; PixelShader = ChangePS; RenderTarget = ChangeTex; }
	pass { VertexShader = PostProcessVS; PixelShader = StillPS; RenderTarget = StillTex; }
	pass { VertexShader = PostProcessVS; PixelShader = StillOldPS; RenderTarget = StillOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = SeenPS; RenderTarget = SeenTex; }
	pass { VertexShader = PostProcessVS; PixelShader = RoomPS; RenderTarget = RoomTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HitPS; RenderTarget = HitTex; }
	pass { VertexShader = PostProcessVS; PixelShader = ShinePS; RenderTarget = ShineTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MixPS; SRGBWriteEnable = true; }
}
}
