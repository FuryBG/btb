using System.Diagnostics.CodeAnalysis;

namespace Betty.Game;

public sealed record PlayResult
{
    private PlayResult(GameOutcome? outcome, PlayRejection? rejection)
    {
        Outcome = outcome;
        Rejection = rejection;
    }

    public GameOutcome? Outcome { get; }

    public PlayRejection? Rejection { get; }

    [MemberNotNullWhen(true, nameof(Outcome))]
    [MemberNotNullWhen(false, nameof(Rejection))]
    public bool IsPlayed
    {
        get { return Outcome is not null; }
    }

    public static PlayResult Played(GameOutcome outcome)
    {
        return new PlayResult(outcome, null);
    }

    public static PlayResult Rejected(PlayRejection rejection)
    {
        return new PlayResult(null, rejection);
    }
}
