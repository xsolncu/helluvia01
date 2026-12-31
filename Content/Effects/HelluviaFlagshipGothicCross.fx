// OVERHAULED Obsidian-Core Aggressive Gothic Cross Shader (Helluvia Sovereign Blade v100_16 — Skill 4 Shadow Assault).
// Pitch-black void interior framed by a living, smoky semi-soft crimson-scarlet edge (neither plastic-sharp nor blurry),
// preserving a razor-sharp aggressive gothic silhouette with barbed flanks & tapered needle tips!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uIgnite01;
float uSeed;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float2 RotOct(float2 p)
{
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.04;
}

float Fbm2(float2 p)
{
    float v = 0.64 * Noise2D(p);
    p = RotOct(p) + float2(17.1, 31.7);
    v += 0.36 * Noise2D(p);
    return v;
}

// Aggressive sleek gothic arm half-width profile with razor diamond flare & twin barbs
float AggressiveGothicHalfWidth(float s, float baseW)
{
    float shaft = lerp(1.0, 0.0, smoothstep(0.42, 1.0, s)) * lerp(1.12, 0.56, smoothstep(0.0, 0.36, s));

    float fMain = max(0.0, 1.0 - abs(s - 0.56) / 0.21);
    float flareMain = (fMain * fMain) * 1.02;

    float fT1 = max(0.0, 1.0 - abs(s - 0.26) / 0.055);
    float thorn1 = (fT1 * fT1) * 0.62;

    float fT2 = max(0.0, 1.0 - abs(s - 0.76) / 0.055);
    float thorn2 = (fT2 * fT2) * 0.45;

    float fHub = max(0.0, 1.0 - s / 0.13);
    float hub = (fHub * fHub) * 0.45;

    float tipCut = 1.0 - smoothstep(0.92, 1.001, s);
    return baseW * (shaft + flareMain + thorn1 + thorn2 + hub) * tipCut;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float ign = saturate(uIgnite01);

    // Hub sits at v = 0.37 (upper third) so the lower stem forms a long aggressive cathedral blade!
    float x = (coords.x - 0.5) * 2.0;   // -1..+1
    float y = (coords.y - 0.37) * 2.0;  // -0.74 (top) .. +1.26 (bottom)
    float ax = abs(x);
    float ay = abs(y);

    // 1. Sleek horizontal arms
    float hLen = 0.78;
    float sx = ax / hLen;
    float hwH = AggressiveGothicHalfWidth(clamp(sx, 0.0, 1.05), 0.038);
    float dH = (sx <= 1.0) ? (ay - hwH) : length(float2(ax - hLen, ay));

    // 2. Vertical arms (top = 0.70, elongated blade stem = 1.20)
    float vLen = (y <= 0.0) ? 0.70 : 1.20;
    float sy = ay / vLen;
    float hwV = AggressiveGothicHalfWidth(clamp(sy, 0.0, 1.05), 0.044);
    float dV = (sy <= 1.0) ? (ax - hwV) : length(float2(ax, ay - vLen));

    // 3. Sharp 45-degree gothic collar cusps right at intersection
    float dCusp = (ax + ay) * 0.70710678 - 0.102;
    float sdfRaw = min(min(dH, dV), dCusp);

    // Taper rim & warp toward the 4 extreme tips so the tips stay needle-sharp!
    float tipProx = saturate(max(sx, sy));
    float tipTaper = lerp(1.0, 0.28, smoothstep(0.68, 0.99, tipProx));

    // Organic smoky edge turbulence (less vector-crisp, alive, NOT blurry!)
    float n1 = Fbm2(float2(x * 7.2 + t * 1.4 + uSeed, y * 7.2 - t * 2.2));
    float n2 = Fbm2(float2(x * 15.5 - t * 2.6 + n1 * 1.6, y * 15.5 + t * 1.8));
    float edgeWarp = ((n1 - 0.5) * 0.015 + (n2 - 0.5) * 0.008) * lerp(1.0, 0.32, smoothstep(0.70, 0.98, tipProx));
    float sdf = sdfRaw + edgeWarp;

    // Semi-soft living silhouette & deep PITCH-BLACK obsidian interior!
    float softEdge = 0.016 * tipTaper + 0.005;
    float blackCore = 1.0 - smoothstep(-0.011 * tipTaper - 0.004, 0.005 * tipTaper + 0.002, sdf);
    float body = 1.0 - smoothstep(-0.006, softEdge, sdf);

    // Living smoky crimson rim hugging the OUTSIDE edge of the black obsidian cross!
    float rimW = 0.018 * tipTaper + 0.004;
    float rimD = (sdf - 0.004 * tipTaper) / rimW;
    float crimsonRim = exp(-(rimD * rimD)) * (0.68 + 0.42 * n2) * (0.72 + 0.35 * ign);

    // Subtle smoky shadow & crimson mist bleeding gently outward from the sharp contours
    float dOut = max(0.0, sdf);
    float auraScale = lerp(1.0, 0.45, smoothstep(0.72, 1.0, tipProx));
    float shD = dOut / ((0.056 + 0.028 * n1) * auraScale);
    float cmD = dOut / ((0.038 + 0.018 * n2) * auraScale);
    float smokyShadow = exp(-(shD * shD)) * (0.50 + 0.38 * n1);
    float crimsonMist = exp(-(cmD * cmD)) * (0.44 + 0.34 * n2) * (0.70 + 0.35 * ign);

    // Whisper-subtle dark ruby hairline crack deep inside the pitch-black obsidian core (keeps interior >94% BLACK!)
    float ridge = saturate(1.0 - abs(n2 * 2.0 - 1.0));
    float innerVein = (ridge * ridge * ridge) * blackCore * 0.16 * ign;

    float3 voidBlack   = float3(0.012, 0.000, 0.008);
    float3 deepCrimson = float3(0.220, 0.008, 0.040);
    float3 vividRed    = float3(0.850, 0.032, 0.102);
    float3 hotScarlet  = float3(1.000, 0.110, 0.180);

    float3 col = lerp(voidBlack, deepCrimson, saturate(crimsonMist * 0.60));
    col += vividRed * (crimsonMist * 0.48 + crimsonRim * 1.15);
    col += hotScarlet * ((crimsonRim * crimsonRim) * 0.68);

    // Pitch-black obsidian core cleanly dominates the interior!
    float3 interiorCol = lerp(voidBlack, deepCrimson, innerVein);
    col = lerp(col, interiorCol, saturate(blackCore * 0.98));

    float qEdge = 1.0 - smoothstep(0.93, 0.996, max(abs(coords.x - 0.5) * 2.0, abs(coords.y - 0.5) * 2.0));
    float alpha = saturate(max(body * 0.98, max(crimsonRim * 0.92, max(crimsonMist * 0.66, smokyShadow * 0.60)))) * qEdge * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipGothicCross
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
