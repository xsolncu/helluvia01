// ULTIMATE Tectonic Seismic Quake Slam Shader (Tectonic Monolith RMB+LMB Counterattack).
// Expanding half-screen earthen shockwave with radial branching molten-amber crust fissures,
// dark basalt rubble shock ring, billowy ochre dust plume, and blazing solar-temple core.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uProgress;      // 0..1 seismic blast lifecycle
float uStackPower;    // 0..1 normalized block stacks (0..5) -> intensifies fissures & solar heat!
float uSeed;

float3 uBasaltDark;   // Crushed dark basalt & rock shadow
float3 uEarthOchre;   // Heavy earthen dust cloud
float3 uMagmaAmber;   // Molten amber-orange tectonic fissures
float3 uSolarCore;    // Blazing Lihzahrd solar-gold core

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

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(19.1, 11.3);
    v += 0.30 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06 + float2(41.7, 23.9);
    v += 0.16 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress);
    float pwr = saturate(uStackPower);

    float2 uv = coords * 2.0 - 1.0;
    float r = length(uv);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(uv.y, uv.x);

    // 1. Expanding jagged earthen shockwave ring
    float ringFront = lerp(0.12, 0.94, pow(prog, 0.56));
    float nDust = Fbm3(uv * 5.2 + float2(uSeed, -t * 1.4));
    float jaggedR = r + (nDust - 0.5) * 0.14;

    float outerWall = exp(-pow((jaggedR - ringFront) / lerp(0.075, 0.125, pwr), 2.0));
    float innerRipple = exp(-pow((jaggedR - (ringFront * 0.68)) / 0.065, 2.0)) * 0.65;
    float dustBody = (1.0 - smoothstep(ringFront - 0.04, ringFront + 0.07, jaggedR))
                   * smoothstep(max(0.01, ringFront - 0.44), ringFront - 0.08, jaggedR);

    // 2. Radial branching tectonic crust fissures radiating from impact epicenter!
    float warpAng = ang + (nDust - 0.5) * 0.58;
    float spokes = abs(sin(warpAng * (5.0 + floor(pwr * 4.0)) + uSeed));
    float crackMain = pow(saturate(1.0 - spokes * 4.6), 2.4) * (1.0 - smoothstep(ringFront - 0.05, ringFront + 0.08, r));
    float crackSub = pow(saturate(1.0 - abs(Fbm3(uv * 8.5 + float2(uSeed * 0.7, r * 3.0)) * 2.0 - 1.0) * 4.2), 2.2)
                   * (1.0 - smoothstep(ringFront * 0.85, ringFront + 0.04, r));
    float fissures = saturate(crackMain * 1.15 + crackSub * 0.75) * (0.72 + 0.45 * pwr);

    // 3. Blazing solar-temple epicenter eruption
    float coreBlast = exp(-r * r * (10.0 + 18.0 * prog)) * pow(1.0 - prog, 1.35) * (0.85 + 0.55 * pwr);

    // 4. Basalt rubble dark contrast -> ochre earth dust -> molten amber fissures -> solar core
    float fade = 1.0 - pow(prog, 1.65);
    float3 col = lerp(uBasaltDark, uEarthOchre, saturate(nDust * 0.85 + dustBody * 0.35));
    col = lerp(col, uMagmaAmber, saturate(outerWall * 0.85 + fissures * 1.15 + innerRipple * 0.70));
    col += uMagmaAmber * (fissures * 0.75 + outerWall * 0.55);
    col += uSolarCore * (coreBlast * 1.55 + fissures * fissures * 0.90 + outerWall * outerWall * 0.55);

    float alpha = saturate(max(dustBody * (0.58 + 0.25 * nDust), max(outerWall * 0.94, max(fissures * 0.95, coreBlast * 0.98)))) * fade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique TectonicQuakeSlam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
