// NEW Stark White Background with 4 Parallax 3D Depth Layers of Red & Black Stars (Helluvia Sovereign Blade v100_11 — Skill 4).
// Rendered in PostDrawTiles strictly BEHIND NPCs, players, projectiles, cross, s_rays, and particles for 1.00s,
// then snaps abruptly off right under a BLACK+RED duotone flicker!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uAspect;
float uCamOffX;
float uCamOffY;
float uSeed;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

// Returns float2(redMask, blackMask) for one parallax depth layer with smooth cell-border taper (ZERO edge clipping!)
float2 StarDepthLayer(float2 uv, float density, float seed, float baseSz, float gateLo, float gateHi, float t, float diagSpike)
{
    float2 g = uv * density + float2(seed * 4.7, -seed * 3.1);
    float2 id = floor(g);
    float2 f = frac(g) - 0.5;

    float h1 = Hash21(id + float2(seed, -seed));
    float h2 = Hash21(id * 1.7 + float2(9.3, 4.1));
    float h3 = Hash21(id * 2.3 + float2(17.1, 5.7));

    // Keep star centers safely inside the cell interior so long spikes never clip on cell edges!
    float2 off = (float2(h1, h2) - 0.5) * 0.34;
    float2 d = f - off;
    float dist = length(d) + 0.0001;

    float twinkle = 0.80 + 0.26 * sin(t * (6.0 + h2 * 7.5) + h1 * 40.0);
    float sz = baseSz * (0.74 + 0.54 * h2) * twinkle;

    float dPin = dist / sz;
    float pin = exp(-(dPin * dPin));

    float dx1 = abs(d.x) / (sz * 0.26);
    float dy1 = abs(d.y) / (sz * 2.65);
    float dx2 = abs(d.x) / (sz * 2.65);
    float dy2 = abs(d.y) / (sz * 0.26);
    float cross4 = exp(-(dx1 * dx1 + dy1 * dy1)) + exp(-(dx2 * dx2 + dy2 * dy2));

    float star = saturate(pin * 1.25 + cross4 * 0.92);

    // Secondary 45-degree cathedral star spikes for closer 3D layers
    float rx = (d.x + d.y) * 0.70710678;
    float ry = (d.x - d.y) * 0.70710678;
    float dr1x = abs(rx) / (sz * 0.24);
    float dr1y = abs(ry) / (sz * 1.45);
    float dr2x = abs(rx) / (sz * 1.45);
    float dr2y = abs(ry) / (sz * 0.24);
    float diag4 = (exp(-(dr1x * dr1x + dr1y * dr1y)) + exp(-(dr2x * dr2x + dr2y * dr2y))) * diagSpike;
    star = saturate(star + diag4 * 0.58);

    // Soft cell border attenuation guarantees zero square edges
    float cellEdge = 1.0 - smoothstep(0.36, 0.495, max(abs(f.x), abs(f.y)));
    float gate = smoothstep(gateLo, gateHi, h1);
    float mask = star * gate * cellEdge;

    float isRed = step(0.47, h3);
    return float2(mask * isRed, mask * (1.0 - isRed));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float asp = max(0.5, uAspect);
    float2 p = float2((coords.x - 0.5) * asp, coords.y - 0.5);
    float2 cam = float2(uCamOffX, uCamOffY);

    // 4 Parallax 3D depth layers: deepest faint stars -> mid-deep -> mid-near -> large crisp foreground stars!
    float2 l1 = StarDepthLayer(p * 1.48 + cam * 0.12 + float2(t * 0.010, -t * 0.006), 22.0, uSeed + 1.3, 0.036, 0.70, 0.93, t, 0.0);
    float2 l2 = StarDepthLayer(p * 1.18 + cam * 0.28 + float2(-t * 0.014, t * 0.010), 13.5, uSeed + 4.7, 0.048, 0.68, 0.92, t, 0.25);
    float2 l3 = StarDepthLayer(p * 0.90 + cam * 0.52 + float2(t * 0.020, t * 0.014),  8.0, uSeed + 8.9, 0.062, 0.72, 0.94, t, 0.75);
    float2 l4 = StarDepthLayer(p * 0.66 + cam * 0.85 + float2(-t * 0.026, -t * 0.018), 4.5, uSeed + 14.3, 0.078, 0.76, 0.95, t, 1.0);

    float redStars = saturate(l1.x * 0.44 + l2.x * 0.70 + l3.x * 0.96 + l4.x * 1.18);
    float blkStars = saturate(l1.y * 0.38 + l2.y * 0.66 + l3.y * 0.94 + l4.y * 1.18);

    // Stark pure-white luminous expanse with whisper-subtle edge depth shading
    float radC = length(p);
    float3 pureWhite = float3(0.992, 0.980, 0.984);
    float3 edgeMist  = float3(0.925, 0.892, 0.908);
    float3 vividRed  = float3(0.885, 0.038, 0.112);
    float3 voidBlack = float3(0.020, 0.004, 0.012);

    float3 col = lerp(pureWhite, edgeMist, smoothstep(0.38, 1.22, radC));
    col = lerp(col, vividRed, saturate(redStars * 0.98));
    col = lerp(col, voidBlack, saturate(blkStars * 0.98));

    return float4(saturate(col) * op, op);
}

technique HelluviaFlagshipWhiteStarfield
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
