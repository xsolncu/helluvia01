// ULTIMATE Plaguebringer Tactical Teleport Matrix & Bio-Warhead Blast Shader.
// Rotating segmented targeting reticle, 4 tactical lock-on brackets, expanding shattering
// hexagonal containment grid, and incandescent toxic-lime quantum flash.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uProgress;      // 0 = quantum lock flash, 1 = hex matrix shatter & vanish
float uMode;          // 0 = teleport/extraction, 1 = lethal phase-dodge shield, 2 = rocket warhead blast
float uSeed;

float3 uDarkObsidian;
float3 uPlagueGreen;
float3 uAcidCore;
float3 uHazardYellow;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float HexEdge(float2 p)
{
    float2 r = float2(1.0, 1.7320508);
    float2 h = r * 0.5;
    float2 a = fmod(abs(p), r) - h;
    float2 b = fmod(abs(p - h), r) - h;
    float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
    return max(dot(abs(gv), normalize(r)), abs(gv.x));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float p = saturate(uProgress);
    float2 uv = coords * 2.0 - 1.0;
    float r = length(uv);
    if (r > 0.99)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(uv.y, uv.x);

    // Expanding outer tactical reticle ring with rotating segments!
    float ringR = lerp(0.24, 0.88, pow(p, 0.55));
    float ringBand = exp(-pow((r - ringR) / 0.038, 2.0));
    float seg = smoothstep(-0.15, 0.25, sin(ang * 4.0 + t * 5.2 + uSeed));
    float outerRing = ringBand * (0.45 + 0.55 * seg);

    // Counter-rotating inner precision dial with 12 tactical ticks
    float innerR = lerp(0.14, 0.58, pow(p, 0.65));
    float innerBand = exp(-pow((r - innerR) / 0.024, 2.0));
    float ticks = smoothstep(0.35, 0.75, sin(ang * 12.0 - t * 7.5));
    float innerRing = innerBand * (0.35 + 0.65 * ticks);

    // 4 sharp diagonal lock-on brackets at 45/135/225/315 deg
    float diag = abs(sin(ang * 2.0));
    float bracket = smoothstep(0.88, 0.98, diag) * exp(-pow((r - (ringR + 0.06)) / 0.045, 2.0));

    // Shattering hexagonal containment field inside ringR
    float hex = HexEdge(uv * (6.2 + p * 2.0) + float2(uSeed * 0.3, -t * 1.4));
    float hexWire = smoothstep(0.41, 0.495, hex);
    float hexCellNoise = Hash21(floor(uv * 6.2 + uSeed));
    float hexInside = (1.0 - smoothstep(ringR - 0.10, ringR + 0.03, r)) * smoothstep(p * 0.95 - 0.15, p * 0.95 + 0.22, hexCellNoise + 0.18);
    float hexField = hexInside * (0.28 + 0.72 * hexWire);

    // Intense initial quantum core flash
    float coreFlash = exp(-r * r * (14.0 + 26.0 * p)) * pow(1.0 - p, 1.35);

    // Subtle dark obsidian backing ring for crisp contrast against bright biomes
    float darkCavity = (1.0 - smoothstep(ringR - 0.12, ringR + 0.06, r)) * (1.0 - p) * 0.55;

    float3 accent = (uMode > 0.5) ? uHazardYellow : uPlagueGreen;
    float3 col = lerp(uDarkObsidian, uPlagueGreen, saturate(hexField * 0.90 + outerRing * 0.85));
    col = lerp(col, accent, bracket * 0.85 + innerRing * 0.45);
    col += uPlagueGreen * (outerRing * 0.80 + hexWire * hexInside * 0.75);
    col += uAcidCore * (coreFlash * 1.65 + outerRing * 0.55 + bracket * 0.65);

    float fade = 1.0 - pow(p, 1.85);
    float alpha = saturate(max(darkCavity, max(hexField * 0.86, max(outerRing * 0.96, max(innerRing * 0.85, max(bracket * 0.95, coreFlash * 0.98)))))) * fade * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PlagueTeleportMatrix
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
