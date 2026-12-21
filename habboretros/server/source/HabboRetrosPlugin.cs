using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace HabboRetros;

public sealed class HabboRetrosPlugin : PluginBase
{
    public override void Configure(IPluginBuilder builder) => builder.Services.AddSingleton<Votes>();
}

public static class Permissions
{
    [PermissionKey(Description = "Opens the setup of the HabboRetros votes and uses :habboretros status and reload")]
    public const string Setup = "habboretros.setup";
}

public sealed class Votes
{
    /// <summary>Checks a vote token with HabboRetros and pays the rewards when every reward rule holds.</summary>
    public ValueTask<VerifyAnswer> VerifyAsync(IPlayer player, string token) => throw new NotImplementedException();
}

public sealed class VoteHandlers : IRequestHandler<LinkRequest, LinkAnswer>, IRequestHandler<VerifyRequest, VerifyAnswer>
{
    public ValueTask<LinkAnswer> HandleAsync(LinkRequest request, MessageContext context) => throw new NotImplementedException();

    public ValueTask<VerifyAnswer> HandleAsync(VerifyRequest request, MessageContext context) => throw new NotImplementedException();
}

public sealed class PlayerHandlers : IEventHandler<ClientPartReady>, IMessageHandler<SnoozeMessage>
{
    public ValueTask HandleAsync(ClientPartReady e, EventContext context) => throw new NotImplementedException();

    public ValueTask HandleAsync(SnoozeMessage message, MessageContext context) => throw new NotImplementedException();
}

[Command("habboretros", Description = "Opens the window to vote for the hotel on HabboRetros")]
public sealed class VoteCommand : ICommand
{
    public ValueTask ExecuteAsync(CommandContext context) => throw new NotImplementedException();
}

public sealed class SetupHandlers : IRequestHandler<SetupRequest, SetupAnswer>, IRequestHandler<SaveRequest, SetupAnswer>, IRequestHandler<TestRequest, TestAnswer>
{
    public ValueTask<SetupAnswer> HandleAsync(SetupRequest request, MessageContext context) => throw new NotImplementedException();

    public ValueTask<SetupAnswer> HandleAsync(SaveRequest request, MessageContext context) => throw new NotImplementedException();

    public ValueTask<TestAnswer> HandleAsync(TestRequest request, MessageContext context) => throw new NotImplementedException();
}

[Schedule("00:01:00")]
public sealed class VoteAgainAlerts : IScheduledJob
{
    public ValueTask RunAsync(CancellationToken cancellation) => throw new NotImplementedException();
}
