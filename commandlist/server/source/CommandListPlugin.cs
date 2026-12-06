using Plus.Plugin;

namespace CommandList;

public sealed class CommandListPlugin : PluginBase;

/// <summary>Asks for the chat commands that the player may use.</summary>
[Message("commandlist.commands")]
public sealed record CommandsRequest : IRequest<CommandsAnswer>;

/// <param name="Commands">Sorted by name.</param>
public sealed record CommandsAnswer(IReadOnlyList<CommandView> Commands);

/// <param name="Name">The command without the colon, such as <c>ha</c>.</param>
/// <param name="Usage">The words after the command as the hotel writes them, such as <c>%message%</c>. Empty when the command takes no words.</param>
public sealed record CommandView(string Name, string Usage, string Description);

/// <summary>The hotel decides which commands a player may use, so the list changes as soon as the rank of the player changes.</summary>
public sealed class Requests : IRequestHandler<CommandsRequest, CommandsAnswer>
{
    public async ValueTask<CommandsAnswer> HandleAsync(CommandsRequest request, MessageContext context)
    {
        var commands = await context.Player.CommandsAsync();

        return new(commands.Select(command => new CommandView(command.Name, command.Usage, command.Description)).ToList());
    }
}
