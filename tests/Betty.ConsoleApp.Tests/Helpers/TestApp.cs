using Betty.ConsoleApp.Commands;
using Betty.Game;
using Microsoft.Extensions.DependencyInjection;

namespace Betty.ConsoleApp.Tests.Helpers;

//runs the real app: the same wiring as Program, with only the input, the output, the clock and the game replaced
internal static class TestApp
{
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 30, 45, TimeSpan.Zero);

    public const string Prompt = "Please, submit action:";

    //returns the lines the app printed, without prompts and blank lines
    //every round of the game pays winAmount (0 = loss)
    public static async Task<List<string>> RunAsync(decimal winAmount, params string[] input)
    {
        var lines = await RunAndKeepEveryLineAsync(winAmount, input);

        return lines.Where(line => line != Prompt && line != "").ToList();
    }

    //returns every line the app printed, exactly as the player would see them
    public static async Task<List<string>> RunAndKeepEveryLineAsync(decimal winAmount, params string[] input)
    {
        //what the player types, one line each, and everything the app prints
        using var typed = new StringReader(string.Join(Environment.NewLine, input));
        using var printed = new StringWriter();

        var services = new ServiceCollection();
        services.AddBettyConsole(TestConfiguration.Create());

        //the last registration wins, so these replace the real ones
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddSingleton<IGame>(new FixedWinGame(winAmount));
        services.AddSingleton<TextReader>(typed);
        services.AddSingleton<TextWriter>(printed);

        await using var serviceProvider = services.BuildServiceProvider();
        await serviceProvider.GetRequiredService<CommandLoop>().RunAsync();

        return SplitIntoLines(printed.ToString());
    }

    private static List<string> SplitIntoLines(string printed)
    {
        var lines = printed.Split(Environment.NewLine).ToList();

        //the text ends with a line break, which leaves one empty piece at the very end
        if (lines.Count > 0 && lines[^1] == "")
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }
}
