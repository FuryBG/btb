namespace Betty.Game.Tests.Helpers;

//really random, but the same numbers on every run
internal sealed class SeededRandomSource : IRandomSource
{
    private readonly Random _random;

    public SeededRandomSource(int seed)
    {
        _random = new Random(seed);
    }

    public double NextDouble()
    {
        return _random.NextDouble();
    }
}
