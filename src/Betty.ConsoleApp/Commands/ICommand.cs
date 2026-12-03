namespace Betty.ConsoleApp.Commands;

internal interface ICommand
{
    string Name { get; }

    string Usage { get; }

    // Returns the answer for the player, or null when the arguments are not what the command expects.
    Task<string?> ExecuteAsync(string[] arguments, CancellationToken cancellationToken = default);
}
