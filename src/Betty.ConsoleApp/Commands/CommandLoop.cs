using Microsoft.Extensions.Logging;

namespace Betty.ConsoleApp.Commands;

internal sealed class CommandLoop
{
    private const string ExitCommand = "exit";

    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly ILogger<CommandLoop> _logger;
    private readonly Dictionary<string, ICommand> _commands;
    private readonly string _usage;

    public CommandLoop(TextReader input, TextWriter output, IEnumerable<ICommand> commands, ILogger<CommandLoop> logger)
    {
        _input = input;
        _output = output;
        _logger = logger;

        var commandList = commands.ToList();
        _commands = commandList.ToDictionary(command => command.Name, StringComparer.OrdinalIgnoreCase);
        _usage = $"Invalid input. Use: {string.Join(", ", commandList.Select(command => command.Usage))} or {ExitCommand}.";
    }

    public async Task RunAsync(CancellationToken stopRequested = default)
    {
        while (!stopRequested.IsCancellationRequested)
        {
            _output.WriteLine("Please, submit action:");
            var line = await ReadLineAsync(stopRequested);

            // no more input: the player closed it, or the app is stopping
            if (line is null)
            {
                break;
            }

            var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
            {
                continue;
            }

            if (words[0].Equals(ExitCommand, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            _output.WriteLine(await ExecuteAsync(name: words[0], arguments: words[1..], stopRequested));
            _output.WriteLine();
        }

        _output.WriteLine("Thank you for playing! Hope to see you again soon.");

        if (!stopRequested.IsCancellationRequested)
        {
            _output.WriteLine();
            _output.WriteLine("Press any key to exit.");
        }
    }

    private async Task<string?> ReadLineAsync(CancellationToken stopRequested)
    {
        try
        {
            return await _input.ReadLineAsync(stopRequested);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<string> ExecuteAsync(string name, string[] arguments, CancellationToken stopRequested)
    {
        if (!_commands.TryGetValue(name, out var command))
        {
            return _usage;
        }

        try
        {
            // a command answers with null when the arguments are not what it expects
            return await command.ExecuteAsync(arguments, stopRequested) ?? _usage;
        }
        catch (OperationCanceledException) when (stopRequested.IsCancellationRequested)
        {
            // the app is stopping: not an error
            return "Cancelled.";
        }
        catch (Exception ex)
        {
            // one broken command must not end the session
            _logger.LogError(ex, "Command {Command} failed.", command.Name);

            return "Something went wrong, please try again.";
        }
    }
}
