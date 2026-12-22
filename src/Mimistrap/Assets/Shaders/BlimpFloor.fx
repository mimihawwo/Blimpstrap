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
texture FloorHeightOldTex { Width = 1; Height = 1; Format = R32F; };
sampler FloorHeightOld { Texture = FloorHeightOldTex; MinFilter = POINT; MagFilter = POINT; };
texture FloorTex { Width = 1; Height = 1; Format = RGBA16F; };
sampler Floor { Texture = FloorTex; MinFilter = POINT; MagFilter = POINT; };
texture FloorOldTex { Width = 1; Height = 1; Format = RGBA16F; };
sampler FloorOld { Texture = FloorOldTex; MinFilter = POINT; MagFilter = POINT; };
// x floor or not, y light left in corners
texture MaskTex { Width = W4; Height = H4; Format = RG8; };
sampler Mask { Texture = MaskTex; };
texture MaskSoftTex { Width = W4; Height = H4; Format = RG8; };
sampler MaskSoft { Texture = MaskSoftTex; };
// Distances for the reflected rays to hit
texture SolidHalfTex { Width = W4; Height = H4; Format = RG32F; };
sampler SolidHalf { Texture = SolidHalfTex; };
texture SolidTex { Width = W4; Height = H4; Format = R32F; };
sampler Solid { Texture = SolidTex; };
texture HitTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; MipLevels = 7; };
texture ShineTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RGBA16F; };
sampler Shine { Texture = ShineTex; };
sampler Hit { Texture = HitTex; };
// x how far the reflection travels, counted in distances from the camera, y how sure that is
texture TravelTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RG16F; };
sampler Travel { Texture = TravelTex; };
texture TravelOldTex { Width = BUFFER_WIDTH / 2; Height = BUFFER_HEIGHT / 2; Format = RG16F; };
sampler TravelOld { Texture = TravelOldTex; };
sampler TravelExact { Texture = TravelTex; MinFilter = POINT; MagFilter = POINT; };
texture RoomTex { Width = 256; Height = 128; Format = RGBA16F; MipLevels = 7; };
sampler Room { Texture = RoomTex; };
// Text and buttons of the game stay where they are while the camera moves. They are found that way, and not reflected
texture SeenTex { Width = W4; Height = H4; Format = R16F; };
sampler Seen { Texture = SeenTex; };
texture ChangeTex { Width = W4; Height = H4; Format = RGBA16F; MipLevels = 8; };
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
	float votes = tex2Dlod(Normal, float4(0.5, 0.5, 0, 8)).w, old = tex2Dfetch(FloorHeightOld, int2(0, 0)).x;
	float now = tex2Dlod(Height, float4(0.5, 0.5, 0, 8)).x / max(votes, 1e-4);
	if (old >= -1e-6) return now;
	// a step up or down is taken at once, small changes are mostly the guess being unsure
	return lerp(old, now, smoothstep(0.002, 0.02, votes) * lerp(0.12, 0.6, smoothstep(0.1, 0.4, abs(now / old - 1.0))));
}
float FloorHeightOldPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dfetch(FloorHeight, int2(0, 0)).x; }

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

// x how much changed since the last picture, y how bright it is, z how much there is to see there
float4 ChangePS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float now = dot(tex2Dlod(ReShade::BackBuffer, float4(uv, 0, 0)).rgb, float3(0.3, 0.6, 0.1));
	float2 s = 1.0 / float2(W4, H4);
	float detail = 0.0;
	[loop] for (int i = 0; i < 4; i++)
		detail = max(detail, abs(now - dot(tex2Dlod(ReShade::BackBuffer, float4(uv + s * float2(i < 2 ? i * 2 - 1 : 0, i < 2 ? 0 : i * 2 - 5), 0, 0)).rgb, float3(0.3, 0.6, 0.1))));
	return float4(abs(now - tex2Dlod(Seen, float4(uv, 0, 0)).x), now, detail, 1.0);
}
float2 StillPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	// Only when the whole picture moves it is the camera. Somebody dancing in front of it says nothing about the room behind
	float2 all_ = 0.0;
	float parts = 0.0;
	[loop] for (uint i = 0; i < 12; i++)
	{
		float2 part = tex2Dlod(Change, float4((i % 4 + 0.5) / 4.0, (i / 4 + 0.5) / 3.0, 0, 6)).xz;
		all_ += part; parts += smoothstep(0.05, 0.12, part.x / (part.y + 0.002));
	}
	float speed = all_.x / (all_.y + 0.02), moving = smoothstep(0.002, 0.008, all_.x / 12.0) * smoothstep(0.65, 0.85, parts / 12.0);
	// A lamp is plain white and looks the same while it moves; only its edges tell. So plain areas are judged by the edges around them
	float2 near = 0.0;
	near += tex2Dlod(Change, float4(uv, 0, 1)).xz + tex2Dlod(Change, float4(uv, 0, 3)).xz * 0.5 + tex2Dlod(Change, float4(uv, 0, 5)).xz * 0.05;
	float same = 1.0 - smoothstep(0.15, 0.4, near.x / (near.y + 0.002) / max(speed, 0.05));
	return lerp(tex2Dlod(StillOld, float4(uv, 0, 0)).xy, float2(same, 1.0), moving * 0.1 * smoothstep(0.002, 0.012, near.y));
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

// Lamps and other thin things have holes and ragged edges in the guess, and their reflection would come out in shreds. Here the nearest
// distance around counts most, so they are one piece. The floor stays out of it, or it would climb up the walls.
float2 SolidHalfPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float2 sum = 0.0;
	[loop] for (int x = -7; x <= 7; x++)
	{
		float4 at = float4(uv + float2(x / float(W4), 0.0), 0, 0);
		float w = exp(-x * x * 0.045) * (1.001 - tex2Dlod(MaskSoft, at).x);
		sum += float2(pow(0.01 / max(tex2Dlod(DepthSoft, at).x, 0.002), 8.0), 1.0) * w;
	}
	return sum;
}
float SolidPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	float2 sum = 0.0;
	[loop] for (int y = -7; y <= 7; y++) sum += tex2Dlod(SolidHalf, float4(uv + float2(0.0, y / float(H4)), 0, 0)).xy * exp(-y * y * 0.045);
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	return lerp(0.01 / pow(max(sum.x / max(sum.y, 1e-9), 1e-20), 0.125), z, tex2Dlod(MaskSoft, float4(uv, 0, 0)).x);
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

// The point of the floor seen at uv. The guess has bumps that would bend the reflection, and they change all the time, so the floor counts
// as perfectly flat. Only what is clearly higher or lower, like a step, keeps its own distance.
float3 FloorPoint(float2 uv, float3 up)
{
	float z = tex2Dlod(DepthSoft, float4(uv, 0, 0)).x;
	float3 way = Position(uv, 1.0);
	float flat_ = tex2Dfetch(FloorHeight, int2(0, 0)).x / min(dot(way, up), -1e-4);
	return way * lerp(flat_, z, smoothstep(0.2, 0.4, abs(log(max(flat_, 1e-6) / z))));
}

// rgb: what the floor shows there. a: how far away it is, 0 to 1, so near things are sharper
void HitPS(float4 pos : SV_Position, float2 uv : TEXCOORD, out float4 shown : SV_Target0, out float2 travel : SV_Target1)
{
	float3 up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);
	float3 from = FloorPoint(uv, up), ray = reflect(normalize(from), up);
	float z = from.z;
	// where the reflection would be if everything was far away. It changes smoothly, so there are no patches
	float2 away = Screen(float3(ray.xy, max(ray.z, 0.25)));
	float4 around = tex2Dlod(Room, float4(clamp(away, 0.08, 0.92), 0, 4));
	float3 room = around.rgb / around.a * 0.15; // only a hint, or it lies on the floor like fog
	float2 old = tex2Dlod(TravelOld, float4(uv, 0, 0)).xy;
	shown = float4(room, 1.0); travel = 0.0;
	if (Amount <= 0.0 || tex2Dlod(MaskSoft, float4(uv, 0, 0)).x < 0.01) return;

	// Even steps on the screen, so nothing is stepped over. 1/z is straight there
	float reach = ray.z < 0.0 ? min(z * 12.0, z * 0.9 / -ray.z) : z * 12.0;
	float3 to = from + ray * reach;
	float2 a = uv, b = Screen(to);
	float za = 1.0 / z, zb = 1.0 / to.z;
	float2 leave = ((b > a ? 1.0 : 0.0) - a) / (abs(b - a) < 1e-5 ? 1e-5 : b - a);
	float end = saturate(min(leave.x, leave.y)), last = 0.0;
	[loop] for (int i = 1; i <= 44; i++)
	{
		float s = end * pow(i / 44.0, 1.25);
		float ours = 1.0 / lerp(za, zb, s), there = tex2Dlod(Solid, float4(lerp(a, b, s), 0, 0)).x;
		if (ours > there * 1.01)
		{
			// far behind the thing in front: the ray passed it, so there is nothing to show here
			if (ours - there > there * 0.45 + abs(ours - 1.0 / lerp(za, zb, last)) * 1.5) { last = s; continue; }
			float low = last, high = s;
			[loop] for (int k = 0; k < 6; k++)
			{
				float m = (low + high) * 0.5;
				if (1.0 / lerp(za, zb, m) > tex2Dlod(Solid, float4(lerp(a, b, m), 0, 0)).x * 1.01) high = m; else low = m;
			}
			float2 at = lerp(a, b, high);
			// lamps at the top leave the picture first, so that side fades over a longer way or their light ends in a hard line
			float2 edge = smoothstep(0.0, float2(0.12, 0.30), at) * smoothstep(0.0, 0.12, 1.0 - at);
			// a floor does not reflect itself; what looks like that is a bump in the guess
			float far_ = high * zb / lerp(za, zb, high) * reach / z;
			float sure = edge.x * edge.y * (1.0 - tex2Dlod(MaskSoft, float4(at, 0, 0)).x) * World(at);
			// what hangs from the ceiling above the camera is guessed differently every time, so it only gives its light, and nothing pops up at once
			sure *= smoothstep(2.4, 1.3, far_);
			sure = clamp(sure, old.y - 0.08, old.y + 0.12); // comes and goes slowly, or it blinks
			shown = float4(lerp(room, tex2Dlod(Color, float4(at, 0, 0)).rgb, sure), lerp(1.0, saturate(far_ / 1.5), sure));
			travel = float2(far_, sure);
			return;
		}
		last = s;
	}
	// The guess loses thin things for a moment now and then. The last reflection fades out instead of going dark at once
	if (old.y > 0.1)
	{
		float2 at = Screen(from + ray * old.x * z);
		if (any(at < 0.0) || any(at > 1.0)) return;
		travel = float2(old.x, old.y - 0.08);
		shown = float4(lerp(room, tex2Dlod(Color, float4(at, 0, 0)).rgb, travel.y), lerp(1.0, saturate(old.x / 1.5), travel.y));
	}
}

float2 TravelOldPS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target { return tex2Dlod(TravelExact, float4(uv, 0, 0)).xy; }

// Sharp near the thing that is reflected, soft further away
float4 ShinePS(float4 pos : SV_Position, float2 uv : TEXCOORD) : SV_Target
{
	if (Amount <= 0.0 || tex2Dlod(MaskSoft, float4(uv, 0, 0)).x < 0.01) return float4(tex2Dlod(Hit, float4(uv, 0, 0)).rgb, 9.0);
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
	return float4(sum / weight, soft);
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
	if (Amount <= 0.0 || mask.x < 0.01) return color;

	// light and dark lines of the surface act as small bumps
	float2 px = float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT) * 1.5;
	float2 bump = float2(dot(tex2Dlod(Color, float4(uv + float2(px.x, 0), 0, 0)).rgb - tex2Dlod(Color, float4(uv - float2(px.x, 0), 0, 0)).rgb, grey),
		dot(tex2Dlod(Color, float4(uv + float2(0, px.y), 0, 0)).rgb - tex2Dlod(Color, float4(uv - float2(0, px.y), 0, 0)).rgb, grey)) / (here + 0.02);
	bump = clamp(bump, -1.0, 1.0) * Bumps * float2(0.006, 0.012);
	float4 soft = tex2Dlod(Shine, float4(uv + bump, 0, 0));
	float3 shown = soft.rgb, up = normalize(tex2Dfetch(Floor, int2(0, 0)).xyz);

	// Sharp parts are taken from the picture itself: the distance is known, so each pixel can look up its own reflection
	float2 travel = tex2Dlod(Travel, float4(uv, 0, 0)).xy, exact_ = tex2Dlod(TravelExact, float4(uv, 0, 0)).xy;
	travel.x = abs(travel.x - exact_.x) < 0.06 * exact_.x ? travel.x : exact_.x;
	float sharp = smoothstep(1.7, 0.5, soft.a) * smoothstep(0.0, 0.5, exact_.y);
	if (sharp > 0.0)
	{
		float3 from = FloorPoint(uv, up);
		float2 at = Screen(from + reflect(normalize(from), up) * travel.x * from.z) + bump * 0.5;
		float2 size = max(exp2(soft.a) - 0.6, 0.0) * 1.6 * float2(BUFFER_RCP_WIDTH, BUFFER_RCP_HEIGHT);
		float3 sum = tex2Dlod(Color, float4(at, 0, 0)).rgb;
		[loop] for (int i = 0; i < 8; i++)
		{
			float2 way; sincos(i * 2.4, way.y, way.x);
			sum += tex2Dlod(Color, float4(at + way * sqrt((i + 1.0) / 8.0) * size, 0, 0)).rgb;
		}
		shown = lerp(shown, sum / 9.0, sharp * travel.y);
	}

	float facing = saturate(dot(-normalize(Position(uv, 1.0)), up));
	float2 still = tex2Dlod(Still, float4(uv, 0, 0)).xy; // text and buttons on top of the floor stay as they are
	hud *= 1.0 - smoothstep(0.4, 0.7, still.x) * smoothstep(0.85, 0.97, still.y);
	float amount = Amount * lerp(0.25, 1.0, pow(1.0 - facing, 2.0)) * mask.x * hud;
	return color * (1.0 - amount * 0.2) + shown * amount; // the floor keeps its own pattern, the reflection lies on top like light
}

technique BlimpFloor < ui_label = "Floor reflections (Blimpstrap)"; ui_tooltip = "Reflections on floors and shadows in corners. Made for guessed depth."; >
{
	pass { VertexShader = PostProcessVS; PixelShader = DepthPS; RenderTarget = DepthTex; }
	pass { VertexShader = PostProcessVS; PixelShader = DepthSoftPS; RenderTarget = DepthSoftTex; }
	pass { VertexShader = PostProcessVS; PixelShader = NormalPS; RenderTarget = NormalTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HeightPS; RenderTarget = HeightTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorHeightPS; RenderTarget = FloorHeightTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorHeightOldPS; RenderTarget = FloorHeightOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorPS; RenderTarget = FloorTex; }
	pass { VertexShader = PostProcessVS; PixelShader = FloorOldPS; RenderTarget = FloorOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MaskPS; RenderTarget = MaskTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MaskSoftPS; RenderTarget = MaskSoftTex; }
	pass { VertexShader = PostProcessVS; PixelShader = SolidHalfPS; RenderTarget = SolidHalfTex; }
	pass { VertexShader = PostProcessVS; PixelShader = SolidPS; RenderTarget = SolidTex; }
	pass { VertexShader = PostProcessVS; PixelShader = ChangePS; RenderTarget = ChangeTex; }
	pass { VertexShader = PostProcessVS; PixelShader = StillPS; RenderTarget = StillTex; }
	pass { VertexShader = PostProcessVS; PixelShader = StillOldPS; RenderTarget = StillOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = SeenPS; RenderTarget = SeenTex; }
	pass { VertexShader = PostProcessVS; PixelShader = RoomPS; RenderTarget = RoomTex; }
	pass { VertexShader = PostProcessVS; PixelShader = HitPS; RenderTarget0 = HitTex; RenderTarget1 = TravelTex; }
	pass { VertexShader = PostProcessVS; PixelShader = TravelOldPS; RenderTarget = TravelOldTex; }
	pass { VertexShader = PostProcessVS; PixelShader = ShinePS; RenderTarget = ShineTex; }
	pass { VertexShader = PostProcessVS; PixelShader = MixPS; SRGBWriteEnable = true; }
}
}
