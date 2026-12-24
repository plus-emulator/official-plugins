using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;

namespace HabboRetros;

public sealed class HabboRetrosPlugin : PluginBase
{
    public override void Configure(IPluginBuilder builder) => builder.Services
        .AddSingleton<ConfigStore>()
        .AddSingleton<HabboRetrosApi>()
        .AddSingleton<Sessions>()
        .AddSingleton<Throttle>()
        .AddSingleton<PlayerState>()
        .AddSingleton<WebsiteChecks>()
        .AddSingleton<Votes>();

    public override async ValueTask StartAsync(IPluginContext context, CancellationToken cancellation) =>
        await context.Services.GetRequiredService<ConfigStore>().LoadAsync();
}

public static class Permissions
{
    [PermissionKey(Description = "Opens the setup of the HabboRetros votes and uses :habboretros status and reload")]
    public const string Setup = "habboretros.setup";
}

[Texts]
public sealed class HabboRetrosTexts
{
    public string VoteAgain { get; set; } = "You can vote for {hotel} on HabboRetros again. Type :habboretros to vote.";
    public string TheHotel { get; set; } = "the hotel";
    public string Collected { get; set; } = "Thanks for voting for {hotel}! You got the reward of your last vote.";
    public string NoClient { get; set; } = "The vote window needs the Volt client. Open the hotel again and type :habboretros.";
    public string NotSetUp { get; set; } = "The HabboRetros votes are not set up yet. Type :habboretros setup.";
    public string Status { get; set; } = "HabboRetros: {name} ({slug}) is {status}. Rank: {rank}. Votes today: {votes}. Rewards: {rewards}. Last error: {error}.";
    public string StatusFailed { get; set; } = "HabboRetros did not answer: {error}";
    public string NoError { get; set; } = "none";
    public string UnpaidRewards { get; set; } = "{count} rewards of votes are not paid yet. The plugin pays them when the player logs in again.";
    public string FailedEffects { get; set; } = "{count} effects of votes failed. The log names the player and the effect, so you can give it by hand.";
    public string RefusedRewards { get; set; } = "The hotel refused {count} rewards of votes, for example a badge that the hotel does not have. The log names the player and the reward, so you can give it by hand.";
    public string UncertainRewards { get; set; } = "{count} rewards of votes may be missing, because their payment was cut off. The log names the player and the reward, so you can check it and give it by hand.";
    public string StaffChecks { get; set; } = "{count} vote checks did not get a sure answer, so HabboRetros may have counted these votes. The log names each player. The plugin pays a counted vote by itself when the player logs in within a day. After that, check their votes on HabboRetros and in the plugin's tables before you give a reward by hand, then delete the rows in plg_habboretros_attempts.";
    public string UnsignedVotes { get; set; } = "{count} votes came back without a player. Check the signing secret, the server slug and the clock of the server.";
    public string Reloaded { get; set; } = "The HabboRetros settings and {rewards} rewards are loaded again.";
}

/// <summary>
/// <c>:habboretros</c> opens the vote window for every player. The owner words <c>setup</c>, <c>status</c> and <c>reload</c>
/// need the key <see cref="Permissions.Setup"/>; without it they open the vote window too.
/// </summary>
[Command("habboretros", Description = "Opens the window to vote for the hotel on HabboRetros")]
public sealed class VoteCommand(IClientMessages client, ConfigStore config, HabboRetrosApi api, PlayerState state, Votes votes, ITexts<HabboRetrosTexts> texts) : ICommand
{
    public async ValueTask ExecuteAsync(CommandContext context)
    {
        var player = context.Player;
        var word = context.Arguments.Count > 0 ? context.Arguments[0].ToLowerInvariant() : "";

        if (!player.Has(Permissions.Setup)) {
            word = "";
        }

        switch (word) {
            case "status":
                context.Reply(await StatusAsync());

                var (due, failed, refused, uncertain) = await votes.OwedAsync();

                if (due > 0) {
                    context.Reply(texts.Value.UnpaidRewards.Format(new { count = due }));
                }

                if (failed > 0) {
                    context.Reply(texts.Value.FailedEffects.Format(new { count = failed }));
                }

                if (refused > 0) {
                    context.Reply(texts.Value.RefusedRewards.Format(new { count = refused }));
                }

                if (uncertain > 0) {
                    context.Reply(texts.Value.UncertainRewards.Format(new { count = uncertain }));
                }

                if (await votes.StaffChecksAsync() is > 0 and var unsure) {
                    context.Reply(texts.Value.StaffChecks.Format(new { count = unsure }));
                }

                if (votes.UnsignedVotes > 0) {
                    context.Reply(texts.Value.UnsignedVotes.Format(new { count = votes.UnsignedVotes }));
                }

                break;
            case "reload":
                await config.LoadAsync();
                await state.SendAllAsync();
                context.Reply(texts.Value.Reloaded.Format(new { rewards = config.Current.Rewards.Count }));
                break;
            default:
                if (!client.IsReady(player)) {
                    context.Reply(texts.Value.NoClient);

                    return;
                }

                await client.SendAsync(player, new OpenMessage(word == "setup" ? WindowView.Setup : WindowView.Vote));
                break;
        }
    }

    private async ValueTask<string> StatusAsync()
    {
        var current = config.Current;

        if (!current.Connection.IsComplete) {
            return texts.Value.NotSetUp;
        }

        var lastError = api.LastError;
        var answer = await api.ServerAsync(current.Connection, current.Connection.ApiKey);

        if (answer.Value is not { } server) {
            return texts.Value.StatusFailed.Format(new { error = answer.Message });
        }

        return texts.Value.Status.Format(new
        {
            name = server.Name,
            slug = server.Slug,
            status = server.Status,
            rank = server.Rank == 0 ? texts.Value.NoError : $"{server.Rank}",
            votes = server.VotesToday,
            rewards = current.Rewards.Count,
            error = lastError == "" ? texts.Value.NoError : lastError,
        });
    }
}
