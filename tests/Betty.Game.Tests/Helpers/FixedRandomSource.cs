namespace Betty.Game.Tests.Helpers;

//not exactly random :D gives back the prepared values, one after another
internal sealed class FixedRandomSource : IRandomSource
{
    private readonly Queue<double> _values;

    public FixedRandomSource(params double[] values)
    {
        _values = new Queue<double>(values);
    }

    public double NextDouble()
    {
        return _values.Dequeue();
    }
}
