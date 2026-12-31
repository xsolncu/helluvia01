// ULTIMATE Post-Ravager Occult Blood Vortex Portal Shader (Bloodstone Anathema — Tier 7).
// Swirling 5-arm viscous blood maelstrom with curling blood sleeves/tendrils, pitch-black abyssal maw,
// suspended coagulated clots, and glowing arterial event-horizon rim.
// uFlowDir = +1.0 pulls/sucks inward; uFlowDir = -1.0 spins & spits outward in reverse!
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uOpen01;      // 0..1 portal open / collapse scale
float uFlowDir;     // +1.0 = suction inward, -1.0 = reverse ejection/spit outward!
float uSeed;

float3 uVoidBlack;  // Abyssal blood-black center maw & clots
float3 uVenousDark; // Deep coagulated burgundy sleeves
float3 uArterial;   // Vivid arterial blood-crimson arms & horizon
float3 uWetSpec;    // Sharp glossy ruby-scarlet highlight rim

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
    return float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.06;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise2D(p);
    p = RotOct(p) + float2(15.3, 27.9);
    v += 0.30 * Noise2D(p);
    p = RotOct(p) + float2(39.1, 12.7);
    v += 0.16 * Noise2D(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float open = saturate(uOpen01);
    float op = saturate(uOpacity) * texA * smoothstep(0.0, 0.08, open);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float dirSign = (uFlowDir >= 0.0) ? 1.0 : -1.0;
    float2 p = (coords * 2.0 - 1.0) / max(0.16, open);
    float r = length(p);
    if (r >= 0.995)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, p.x);
    float nWarp = Fbm3(p * 4.2 + float2(t * 0.65 * dirSign + uSeed, -t * 0.75 * dirSign));

    // 5 prominent curling blood vortex sleeves/arms pulling inward (+1) or flinging outward (-1)!
    float swirlAng = ang + pow(max(0.02, r), 0.72) * 4.8 * dirSign - t * 5.2 * dirSign + (nWarp - 0.5) * 0.58;
    float armWave = 0.5 + 0.5 * sin(swirlAng * 5.0 + uSeed);
    float armMain = pow(armWave, 2.15) * smoothstep(0.98, 0.24, r) * smoothstep(0.06, 0.28, r);
    float armFine = pow(0.5 + 0.5 * sin(swirlAng * 10.0 + nWarp * 3.2), 3.0) * smoothstep(0.92, 0.22, r) * 0.55;
    float armSpec = pow(armWave, 5.4) * smoothstep(0.94, 0.22, r) * smoothstep(0.10, 0.28, r);

    // Abyssal dark vortex maw + glowing crimson event horizon
    float mawCore = 1.0 - smoothstep(0.14, 0.34, r + (nWarp - 0.5) * 0.08);
    float mawRim = exp(-pow((r - 0.26 + (nWarp - 0.5) * 0.04) / 0.055, 2.0));

    // Suspended coagulated blood clots racing along the spiral arms
    float2 sUv = float2(cos(swirlAng), sin(swirlAng)) * (r * 5.2) + float2(uSeed, -t * 1.6 * dirSign);
    float clots = smoothstep(0.46, 0.72, Fbm3(sUv));

    float3 col = lerp(uVenousDark, uArterial, saturate(armMain * 1.25 + armFine + mawRim * 0.92));
    col = lerp(col, uVoidBlack, saturate(mawCore * 0.97 + clots * 0.70 * armMain));
    col += uArterial * (mawRim * 0.68 + armSpec * 0.58);
    col += uWetSpec * (armSpec * 0.90 + mawRim * mawRim * 1.05);

    float edgeFade = 1.0 - smoothstep(0.86, 0.99, r);
    float alpha = saturate(max(mawCore * 0.97, max(mawRim * 0.95, max(armMain * 0.92, armFine * 0.70)))) * edgeFade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique BloodstoneVortexPortal
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
