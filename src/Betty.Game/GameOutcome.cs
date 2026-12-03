namespace Betty.Game;

public sealed record GameOutcome(decimal Stake, decimal WinAmount)
{
    public bool IsWin
    {
        get { return WinAmount > 0; }
    }
}
