using System.Numerics;

namespace AlpacaEngine.GameObjects.Components.Particle;

// Runtime state only; the component serializes settings, not living particles.
internal struct Particle
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Age;
    public float Lifetime;
    public float InitialSize;
    public float Amplitude;
    public float SwaySpeed;
    public float Phase;

    public readonly Vector3 VisiblePosition => Position
        + Vector3.UnitX * (Amplitude * MathF.Sin(Phase + SwaySpeed * Age));
}
