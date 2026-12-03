namespace Betty.Game.Internal;

// Good for a demo, not a certified casino RNG.
internal sealed class SystemRandomSource : IRandomSource
{
    public double NextDouble()
    {
        return Random.Shared.NextDouble();
    }
}
