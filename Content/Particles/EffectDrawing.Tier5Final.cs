#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle AbyssalCrimsonSoulOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(10, 6, 24),
        MainColor = new Color(224, 28, 52),
        CoreColor = new Color(255, 198, 210),
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AbyssalNavySoulOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 8, 26),
        MainColor = new Color(26, 92, 232),
        CoreColor = new Color(172, 224, 255),
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AbyssalPressureNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 8, 28),
        MainColor = new Color(216, 36, 72),
        CoreColor = new Color(148, 208, 255),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 6.2f
    };

    public static readonly ParticleSystemStyle AbyssalPressureShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 10, 32),
        MainColor = new Color(44, 114, 245),
        CoreColor = new Color(255, 138, 162),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle WraithCrimsonNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(14, 4, 20),
        MainColor = new Color(242, 34, 78),
        CoreColor = new Color(255, 224, 238),
        Lifetime = 14,
        Drag = 0.89f,
        StretchBySpeed = 6.4f
    };

    public static readonly ParticleSystemStyle WraithVioletShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(16, 6, 30),
        MainColor = new Color(188, 62, 255),
        CoreColor = new Color(255, 216, 252),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle WraithBackstabOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(14, 4, 22),
        MainColor = new Color(255, 42, 92),
        CoreColor = new Color(235, 178, 255),
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };
}
