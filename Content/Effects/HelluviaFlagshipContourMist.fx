// UPGRADED Subtle Outward Smoke-Tongues Aura Shader (Helluvia Sovereign Blade v100_3 — Tier 10).
// Vertically compressed from top & bottom and significantly less dense: leaves unobtrusive, wispy
// black & deep-scarlet smoke "tongues" curling gently outward in all directions from beneath the player!
// Standard MainPS signature, ZERO uMode, ZERO pow().
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uFlowDirX;
float uFlowDirY;
float uSeed;

float3 uVoidBlack;
float3 uDeepCrimson;
float3 uPureScarlet;
float3 uRubyFlash;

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = coords * 2.0 - 1.0;
    float qR = length(p);
    if (qR >= 0.992)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    // Vertically compressed ellipse anchored slightly lower (around torso/feet, NOT towering over head or feet!)
    float2 el = float2(p.x * 1.02, (p.y - 0.08) * 1.48);
    float r = length(el) + 0.0001;
    float ang = atan2(el.y, el.x);
    float2 radDir = el / r;

    // Outward-drifting radial smoke tongues emanating from beneath the player in all directions!
    float2 radAdv = el * 2.8 - radDir * (t * 1.35) + float2(-uFlowDirX * t * 0.75 + uSeed, t * 0.82 - uFlowDirY * t * 0.65);
    float2 q;
    q.x = Fbm2(radAdv * 0.90) - 0.5;
    q.y = Fbm2(radAdv * 0.90 + float2(5.3, 2.7)) - 0.5;
    float wispN = Fbm2(radAdv * 1.45 + q * 2.10);

    // Break ring into delicate individual smoke tongues instead of a solid band
    float tongues = smoothstep(0.32, 0.84, 0.5 + 0.5 * sin(ang * 5.0 + (wispN - 0.5) * 4.8 + t * 1.10 + uSeed));
    float ridge = saturate(1.0 - abs(wispN * 2.0 - 1.0));
    float curl = ridge * ridge;

    // Tight top & bottom vertical squeeze + hollow inner center so player stays crystal clear!
    float vertCrop = 1.0 - smoothstep(0.50, 0.84, abs(p.y - 0.04));
    float innerHollow = smoothstep(0.16, 0.42, r);
    float outerFade = 1.0 - smoothstep(0.45, 0.96, r + (wispN - 0.5) * 0.28);

    float wispMask = innerHollow * outerFade * vertCrop * saturate(tongues * 0.72 + curl * 0.55) * smoothstep(0.28, 0.78, wispN);
    if (wispMask <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 col = lerp(uVoidBlack, uDeepCrimson, saturate(wispN * 0.95));
    col = lerp(col, uPureScarlet, saturate(curl * tongues * 0.85));
    col += uRubyFlash * (curl * curl * tongues * 0.45);

    float quadFade = 1.0 - smoothstep(0.84, 0.992, qR);
    float alpha = saturate(wispMask * 0.68) * quadFade * op;
    if (alpha <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    return float4(saturate(col) * alpha, alpha);
}

technique HelluviaFlagshipContourMist
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
