using System.Text.RegularExpressions;
using Plus.Plugin;

namespace HabboRetros;

/// <summary>The setup window of the owner. Every request checks the permission key again, because any client part can send it.</summary>
public sealed partial class SetupHandlers(ConfigStore config, HabboRetrosApi api, PlayerState state, IFurniDirectory furni)
    : IRequestHandler<SetupRequest, SetupAnswer>, IRequestHandler<SaveRequest, SetupAnswer>, IRequestHandler<TestRequest, TestAnswer>
{
    private const string Hidden = "••••";

    private static readonly SetupAnswer NoPermission = new(false, "no_permission", null);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    private static partial Regex SlugShape();

    [GeneratedRegex("^hrk_[A-Za-z0-9_-]{4,190}$")]
    private static partial Regex KeyShape();

    [GeneratedRegex("^hrus_[A-Za-z0-9_-]{4,190}$")]
    private static partial Regex SecretShape();

    public async ValueTask<SetupAnswer> HandleAsync(SetupRequest request, MessageContext context) =>
        context.Player.Has(Permissions.Setup) ? new SetupAnswer(true, "", await ViewAsync()) : NoPermission;

    public async ValueTask<SetupAnswer> HandleAsync(SaveRequest request, MessageContext context)
    {
        if (!context.Player.Has(Permissions.Setup)) {
            return NoPermission;
        }

        var row = await config.RowAsync();
        var slug = request.Slug.Trim().ToLowerInvariant();
        var key = request.ApiKey.Trim();
        var secret = request.Secret.Trim();

        if (!SlugShape().IsMatch(slug)) {
            return Refused("slug");
        }

        if (key != "" && !KeyShape().IsMatch(key)) {
            return Refused("api_key");
        }

        if (secret != "" && !SecretShape().IsMatch(secret)) {
            return Refused("secret");
        }

        if (request.Rewards.Count > ConfigStore.MostRewards) {
            return Refused("too_many_rewards");
        }

        var rewards = new List<RewardRow>();

        foreach (var line in request.Rewards) {
            var (reward, error) = await RowOfAsync(rewards.Count + 1, line);

            if (reward == null) {
                return Refused(error);
            }

            rewards.Add(reward);
        }

        row.Slug = slug;
        row.ApiKey = key == "" ? row.ApiKey : key;
        row.Secret = secret == "" ? row.Secret : secret;
        row.Popup = ConfigStore.NameOf(request.Popup);
        row.PopupDelaySeconds = Math.Clamp(request.PopupDelaySeconds, 0, 60);
        row.OpenIn = ConfigStore.NameOf(request.OpenIn);
        row.Toolbar = request.Toolbar;
        row.GraceHours = Math.Clamp(request.GraceHours, ConfigStore.ShortestGrace, ConfigStore.LongestGrace);
        row.BubbleAlert = request.BubbleAlert;
        await config.SaveAsync(row, rewards);
        await KeepHotelNameAsync();
        await state.SendAllAsync();

        return new SetupAnswer(true, "", await ViewAsync());
    }

    public async ValueTask<TestAnswer> HandleAsync(TestRequest request, MessageContext context)
    {
        if (!context.Player.Has(Permissions.Setup)) {
            return new TestAnswer(false, "no_permission", "", null);
        }

        var connection = config.Current.Connection;
        var key = request.ApiKey.Trim() == "" ? connection.ApiKey : request.ApiKey.Trim();

        if (key == "") {
            return new TestAnswer(false, "not_configured", "", null);
        }

        var answer = await api.ServerAsync(connection, key);

        if (answer.Value is not { } server) {
            return new TestAnswer(false, answer.Failure switch
            {
                ApiFailure.BadKey => "bad_key",
                ApiFailure.Hidden => "server_hidden",
                ApiFailure.NotFound => "not_found",
                ApiFailure.RateLimited => "rate_limited",
                ApiFailure.Invalid => "invalid",
                _ => "unreachable",
            }, answer.Message, null);
        }

        var slug = request.Slug.Trim() == "" ? connection.Slug : request.Slug.Trim().ToLowerInvariant();

        return server.Slug == slug ? new TestAnswer(true, "", "", server) : new TestAnswer(false, "wrong_slug", server.Slug, server);
    }

    private static SetupAnswer Refused(string error) => new(false, error, null);

    /// <summary>Takes the hotel name from HabboRetros when the saved key and slug belong together. A failed call keeps the old name.</summary>
    private async ValueTask KeepHotelNameAsync()
    {
        var connection = config.Current.Connection;

        if (connection.IsComplete && await api.ServerAsync(connection, connection.ApiKey) is { Value: { Name.Length: > 0 } server } && server.Slug == connection.Slug) {
            await config.SetHotelNameAsync(server.Name);
        }
    }

    private async ValueTask<SetupView> ViewAsync()
    {
        var row = await config.RowAsync();
        var current = config.Current;

        return new SetupView(
            row.Slug,
            Mask(row.ApiKey, "hrk_"),
            Mask(row.Secret, "hrus_"),
            current.Popup,
            current.PopupDelaySeconds,
            current.OpenIn,
            current.Toolbar,
            current.GraceHours,
            current.BubbleAlert,
            current.Rewards.Select(reward => reward.Line).ToList());
    }

    /// <summary>Shows that a secret is set and which one, without the secret: <c>hrk_••••abcd</c>.</summary>
    private static string Mask(string value, string prefix) =>
        value.Length < prefix.Length + 8 ? (value == "" ? "" : prefix + Hidden) : prefix + Hidden + value[^4..];

    /// <summary>The row of a reward line from the setup window, or the error code of its first wrong value.</summary>
    private async ValueTask<(RewardRow? Row, string Error)> RowOfAsync(int id, RewardLine line)
    {
        if (line.Day is < 0 or 1 or > 365) {
            return (null, "reward_day");
        }

        var row = new RewardRow { Id = id, Day = line.Day, Repeat = line.Day > 0 && line.Repeat, Kind = ConfigStore.NameOf(line.Kind) };

        switch (line.Kind) {
            case RewardKind.Currency:
                if (line.Currency < -1) {
                    return (null, "reward_currency");
                }

                if (line.Amount is < 1 or > 1_000_000) {
                    return (null, "reward_amount");
                }

                (row.Currency, row.Amount) = (line.Currency, line.Amount);
                break;
            case RewardKind.Furni:
                var definition = line.FurniId > 0 ? await furni.FindAsync(line.FurniId) : line.FurniName.Trim() != "" ? await furni.FindAsync(line.FurniName.Trim()) : null;

                if (definition == null) {
                    return (null, "reward_furni");
                }

                if (line.Amount is < 1 or > 100) {
                    return (null, "reward_amount");
                }

                (row.FurniId, row.Amount) = (definition.Id, line.Amount);
                break;
            case RewardKind.Badge:
                if (line.Badge.Trim() is not { Length: >= 1 and <= 35 } badge) {
                    return (null, "reward_badge");
                }

                (row.Badge, row.Amount) = (badge, 1);
                break;
            case RewardKind.Effect:
                if (line.EffectId is < 1 or > 99_999 || line.EffectSeconds is < 1 or > 365 * 24 * 3600) {
                    return (null, "reward_effect");
                }

                (row.EffectId, row.EffectSeconds, row.Amount) = (line.EffectId, line.EffectSeconds, 1);
                break;
            default:
                return (null, "reward_kind");
        }

        return (row, "");
    }
}
