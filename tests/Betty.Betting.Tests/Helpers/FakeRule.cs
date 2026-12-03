using Betty.Betting.Rules;

namespace Betty.Betting.Tests.Helpers;

//a bet rule that allows or refuses every bet as told and remembers what it was asked
internal sealed class FakeRule : IBetRule
{
    private readonly BetRuleViolation? _violation;

    private FakeRule(BetRuleViolation? violation)
    {
        _violation = violation;
    }

    public List<BetRequest> Asked { get; } = new();

    public static FakeRule ThatAllows()
    {
        return new FakeRule(null);
    }

    public static FakeRule ThatRefuses(string name)
    {
        return new FakeRule(new BetRuleViolation(name, $"{name} says no."));
    }

    public Task<BetRuleViolation?> CheckAsync(BetRequest bet, CancellationToken cancellationToken = default)
    {
        Asked.Add(bet);

        return Task.FromResult(_violation);
    }
}
