using Betty.ConsoleApp.Tests.Helpers;

namespace Betty.ConsoleApp.Tests.Commands;

public class CommandLoopTests
{
    private const string Usage = "Invalid input. Use: deposit <amount>, withdraw <amount>, bet <amount>, history or exit.";

    [Fact]
    public async Task Deposit_PrintsAmountAndNewBalance()
    {
        var output = await TestApp.RunAsync(0m, "deposit 10", "exit");

        Assert.Equal("Your deposit of $10.00 was successful. Your current balance is: $10.00", output[0]);
    }

    [Fact]
    public async Task Withdraw_PrintsAmountAndNewBalance()
    {
        var output = await TestApp.RunAsync(0m, "deposit 44.15", "withdraw 44.00", "exit");

        Assert.Equal("Your withdrawal of $44.00 was successful. Your current balance is: $0.15", output[1]);
    }

    [Fact]
    public async Task Bet_Win_PrintsWinAndNewBalance()
    {
        var output = await TestApp.RunAsync(35.35m, "deposit 10", "bet 5", "exit");

        Assert.Equal("Congrats - you won $35.35! Your current balance is: $40.35", output[1]);
    }

    [Fact]
    public async Task Bet_Loss_PrintsNewBalance()
    {
        var output = await TestApp.RunAsync(0m, "deposit 54.15", "bet 10", "exit");

        Assert.Equal("No luck this time! Your current balance is: $44.15", output[1]);
    }

    [Fact]
    public async Task History_ListsEveryMovementOfMoneyInOrder()
    {
        var output = await TestApp.RunAsync(7.50m, "deposit 10", "bet 5", "withdraw 2", "history", "exit");

        string[] expected =
        [
            "1. 12:30:45 Deposit $10.00 -> balance $10.00",
            "2. 12:30:45 Bet $5.00 -> balance $5.00",
            "3. 12:30:45 Win $7.50 -> balance $12.50",
            "4. 12:30:45 Withdrawal $2.00 -> balance $10.50"
        ];

        Assert.Equal(expected, output.Skip(3).Take(4));
    }

    [Theory]
    [InlineData("deposit abc")]
    [InlineData("deposit -5")]
    [InlineData("jackpot 5")]
    [InlineData("history 5")]
    public async Task InvalidInput_PrintsUsage(string line)
    {
        var output = await TestApp.RunAsync(0m, line, "exit");

        Assert.Equal(Usage, output[0]);
    }

    [Fact]
    public async Task Exit_SaysGoodbyeAndAsksForAKey()
    {
        var lines = await TestApp.RunAndKeepEveryLineAsync(0m, "exit");

        Assert.Equal(
            [
                TestApp.Prompt,
                "Thank you for playing! Hope to see you again soon.",
                "",
                "Press any key to exit."
            ],
            lines);
    }
}
