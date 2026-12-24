using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace HabboRetros.Tests;

public sealed class HabboRetrosTests
{
    private static readonly RoomInfo Lobby = new(new(1), "Lobby", new(99), "Owner");
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static RewardRow Credits(int id, int amount, int day = 0, bool repeat = false) => Currency(id, -1, amount, day, repeat);

    private static RewardRow Currency(int id, int type, int amount, int day = 0, bool repeat = false) =>
        new() { Id = id, Day = day, Repeat = repeat, Kind = "currency", Currency = type, Amount = amount };

    private static readonly RewardRow[] EveryVote = [Credits(1, 100), Currency(2, 0, 10)];

    /// <summary>A hotel whose owner set up the plugin with the fake HabboRetros, and loaded the rewards again.</summary>
    private static async Task<FakeHotel> StartAsync(FakeHabboRetros api, Action<ConfigRow>? change = null, RewardRow[]? rewards = null, Action<FakeHotel>? before = null)
    {
        var hotel = await FakeHotel.StartAsync<HabboRetrosPlugin>();
        before?.Invoke(hotel);
        var config = new ConfigRow { Slug = FakeHabboRetros.Slug, ApiKey = FakeHabboRetros.Key, Secret = FakeHabboRetros.Secret, ApiBase = api.Url };
        change?.Invoke(config);
        await hotel.Storage.Table<ConfigRow>().UpsertAsync(config);
        var table = hotel.Storage.Table<RewardRow>();

        foreach (var row in await table.RangeAsync(row => row.Id, int.MinValue, int.MaxValue, 1000)) {
            await table.DeleteAsync(row.Id);
        }

        foreach (var row in rewards ?? EveryVote) {
            await table.UpsertAsync(row);
        }

        var owner = await hotel.LoginAsync("Owner");
        owner.Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(owner, Lobby);
        await hotel.SayAsync(owner, ":habboretros reload");

        return hotel;
    }

    private static async Task<FakePlayer> ReadyAsync(FakeHotel hotel, string name)
    {
        var player = await hotel.LoginAsync(name);
        await hotel.ClientReadyAsync(player);

        return player;
    }

    private static async Task ReloginAsync(FakeHotel hotel, FakePlayer player)
    {
        await hotel.LogoutAsync(player);
        await hotel.LoginAsync(player);
        await hotel.ClientReadyAsync(player);
    }

    /// <summary>Waits for the website checks that run beside the queue, then lets the queue run what they handed to it.</summary>
    private static async Task SettleAsync(FakeHotel hotel, FakePlayer player)
    {
        await hotel.Services.GetRequiredService<WebsiteChecks>().IdleAsync();
        await hotel.RequestFromClientAsync(player, new SetupRequest());
    }

    /// <summary>Sends a vote token as the client part does and returns the answer that came back for it.</summary>
    private static async Task<VerifyAnswer> VerifyAsync(FakeHotel hotel, FakePlayer player, string token)
    {
        var before = player.Messages.OfType<VerifyAnswer>().Count();
        await hotel.SendFromClientAsync(player, new VerifyMessage(token));
        await DrainChecksAsync(hotel, player);

        return Assert.Single(player.Messages.OfType<VerifyAnswer>().Skip(before));
    }

    /// <summary>Waits for the checks with HabboRetros that run beside the queue, then lets the queue run what they handed to it.</summary>
    private static async Task DrainChecksAsync(FakeHotel hotel, FakePlayer player)
    {
        await hotel.Services.GetRequiredService<Votes>().IdleAsync();
        await hotel.RequestFromClientAsync(player, new SetupRequest());
    }

    private static async Task WaitUntilAsync(Func<bool> done, string what)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        while (!done()) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Waited too long for {what}.");
            await Task.Delay(20);
        }
    }

    /// <summary>The answer of votes/check for the player, by the value that the plugin signs for them.</summary>
    private static async Task<FakePlayer> WithWebsiteVoteAsync(FakeHotel hotel, FakeHabboRetros api, string name, JsonObject vote)
    {
        var player = hotel.AddPlayer(name);
        api.CheckReplies[$"{player.Id.Value}"] = vote;
        await hotel.LoginAsync(player);
        await hotel.ClientReadyAsync(player);

        return player;
    }

    private static StateMessage LastState(FakePlayer player) => player.Messages.OfType<StateMessage>().Last();

    private static int Wallet(FakePlayer player, Currency currency) => player.Wallet.GetValueOrDefault(currency);

    [Fact]
    public async Task TheVoteLinkCarriesThePlayerIdSignedWithTheSecret()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");

        var link = await hotel.RequestFromClientAsync(frank, new LinkRequest());

        Assert.True(link.Ok);
        Assert.StartsWith($"{api.Url}/servers/plushotel/vote?minimal=1&return=1&user=v1.", link.Url);
        Assert.Equal(SignedUser.Create($"{frank.Id.Value}", "plushotel", FakeHabboRetros.Secret, Start), link.Url.Split("&user=")[1]);
        Assert.Equal(
            "v1.eyJ1IjoiMTIzNCIsImgiOiJwbHVzaG90ZWwiLCJ0IjoxNzk2NjQ0ODAwfQ.WJE1s_2_c7FJK0KCv3xtA5BRWCoV5E4r9eafLl81HG0",
            SignedUser.Create("1234", "plushotel", FakeHabboRetros.Secret, Start));
    }

    [Fact]
    public async Task TheVoteLinkIsSignedAgainForEachClick()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");

        var first = await hotel.RequestFromClientAsync(frank, new LinkRequest());
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(15));
        var second = await hotel.RequestFromClientAsync(frank, new LinkRequest());

        Assert.NotEqual(first.Url, second.Url);
    }

    [Fact]
    public async Task WithoutSetupThereIsNoLinkAndNoPopup()
    {
        await using var hotel = await FakeHotel.StartAsync<HabboRetrosPlugin>();
        var frank = await ReadyAsync(hotel, "Frank");

        var link = await hotel.RequestFromClientAsync(frank, new LinkRequest());
        var verify = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(new LinkAnswer(false, "not_configured", ""), link);
        Assert.Equal(VoteOutcome.NotConfigured, verify.Outcome);
        Assert.False(LastState(frank).Configured);
        Assert.False(LastState(frank).Popup);
    }

    [Fact]
    public async Task ACountedVoteOfThePlayerPaysTheRewardsOnce()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "frank", Start));

        var first = await VerifyAsync(hotel, frank, "token-1");
        var second = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Granted, first.Outcome);
        Assert.Equal([(-1, 100), (0, 10)], first.Rewards.Select(reward => (reward.Currency, reward.Amount)));
        Assert.Empty(first.Bonus);
        Assert.Equal(1, first.Streak);
        Assert.Equal(Start.UtcDateTime.AddHours(24), first.NextVoteAt);
        Assert.Equal(VoteOutcome.AlreadyUsed, second.Outcome);
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(10, Wallet(frank, Plus.Plugin.Currency.Duckets));
        Assert.False(LastState(frank).CanVote);
        Assert.Equal(Start.UtcDateTime.AddHours(24), LastState(frank).NextVoteAt);

        var row = await hotel.Storage.Table<VoteRow>().GetAsync("501");
        Assert.Equal((frank.Id, "counted", 1, true), (row!.PlayerId, row.Status, row.StreakDay, row.Rewarded));
    }

    private static GrantRow Owed(string voteId, int line, FakePlayer player, string kind, string once, int currency = 0, int amount = 1, string badge = "", int effectId = 0) =>
        new() { VoteId = voteId, Line = line, PlayerId = player.Id, DuePlayer = player.Id, Kind = kind, Currency = currency, Amount = amount, Badge = badge, EffectId = effectId, EffectSeconds = effectId > 0 ? 600 : 0, OnceKey = once };

    /// <summary>A counted vote whose rewards are not all paid, as after a failed call or a stop of the emulator.</summary>
    private static async Task OweAsync(FakeHotel hotel, FakePlayer player, string voteId, params GrantRow[] lines)
    {
        await hotel.Storage.Table<VoteRow>().UpsertAsync(new VoteRow { VoteId = voteId, PlayerId = player.Id, Username = player.Name, VotedAt = Start.UtcDateTime, Status = "counted", StreakDay = 1 });

        foreach (var line in lines) {
            await hotel.Storage.Table<GrantRow>().UpsertAsync(line);
        }
    }

    private static async Task<IReadOnlyList<string>> GrantStatesAsync(FakeHotel hotel, FakePlayer player) =>
        (await hotel.Storage.Table<GrantRow>().WhereAsync(row => row.PlayerId, player.Id, 100)).OrderBy(row => row.VoteId).ThenBy(row => row.Line).Select(row => $"{row.VoteId}:{row.Line}:{row.State}").ToList();

    [Fact]
    public async Task AnUnpaidRewardIsPaidAtTheNextLoginWithItsOwnKey()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await hotel.LoginAsync("Frank");
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 40), Owed("900", 1, frank, "badge", $"badge:{frank.Id}:OLDVOTE", badge: "OLDVOTE"));

        await hotel.ClientReadyAsync(frank);
        await ReloginAsync(hotel, frank);

        Assert.Equal(40, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Contains("OLDVOTE", frank.Badges);
        Assert.Equal(["900:0:done", "900:1:done"], await GrantStatesAsync(hotel, frank));
        Assert.True((await hotel.Storage.Table<VoteRow>().GetAsync("900"))!.Rewarded);
    }

    [Fact]
    public async Task ARewardThatPaidBeforeIsNotPaidAgain()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await hotel.LoginAsync("Frank");
        await hotel.Services.GetRequiredService<IPlayers>().Actions.GiveCurrencyAsync(frank.Id, Plus.Plugin.Currency.Credits, 40, OnceKey.Forever("vote:900:1"));
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 40));

        await hotel.ClientReadyAsync(frank);

        Assert.Equal(40, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(["900:0:unsure"], await GrantStatesAsync(hotel, frank));
    }

    [Fact]
    public async Task AnUnpaidEffectIsNeverGivenAgainByItself()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await hotel.LoginAsync("Frank");
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "effect", "", effectId: 12));

        await hotel.ClientReadyAsync(frank);

        Assert.Empty(frank.Effects);
        Assert.Equal(["900:0:failed"], await GrantStatesAsync(hotel, frank));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("effect 12") && line.Message.Contains("by hand"));
    }

    [Fact]
    public async Task UnpaidRewardsOfAnOlderVoteArePaidAfterAVerify()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 40));
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal([(-1, 100), (0, 10)], answer.Rewards.Select(reward => (reward.Currency, reward.Amount)));
        Assert.Equal(140, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(["501:0:done", "501:1:done", "900:0:done"], await GrantStatesAsync(hotel, frank));
        var keys = (await hotel.Storage.Table<GrantRow>().WhereAsync(row => row.PlayerId, frank.Id, 100)).Where(row => row.VoteId == "501").Select(row => row.OnceKey);
        Assert.Equal(["vote:501:1", "vote:501:2"], keys.Order());
    }

    [Fact]
    public async Task StatusTellsTheOwnerAboutUnpaidRewards()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var away = hotel.AddPlayer("Away");
        var frank = await hotel.LoginAsync("Frank");
        await OweAsync(hotel, away, "900", Owed("900", 0, away, "currency", "vote:900:1", currency: -1, amount: 40));
        await OweAsync(hotel, frank, "901", Owed("901", 0, frank, "effect", "", effectId: 12));
        await hotel.ClientReadyAsync(frank);

        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 rewards of votes are not paid yet"));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 effects of votes failed"));
    }

    [Fact]
    public async Task VerifySendsTheTokenWithTheApiKey()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        await VerifyAsync(hotel, frank, "token-1");

        var verify = Assert.Single(api.Requests, request => request.Path == "/api/v2/vote-tokens/verify");
        Assert.Equal(("POST", $"Bearer {FakeHabboRetros.Key}"), (verify.Method, verify.Authorization));
        Assert.Equal("token-1", JsonNode.Parse(verify.Body)!["token"]!.GetValue<string>());
    }

    [Fact]
    public async Task AVoteThatWasNotConsumedNowPaysNothing()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start), consumedNow: false);

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.AlreadyUsed, answer.Outcome);
        Assert.DoesNotContain(frank.Wallet, pair => pair.Value != 0);
    }

    [Theory]
    [InlineData("pending", true, VoteOutcome.Pending)]
    [InlineData("counted", false, VoteOutcome.Pending)]
    [InlineData("rejected", false, VoteOutcome.Rejected)]
    public async Task AVoteThatIsNotCountedPaysNothing(string status, bool counted, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start, status, counted));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(outcome, answer.Outcome);
        Assert.DoesNotContain(frank.Wallet, pair => pair.Value != 0);
    }

    [Theory]
    [InlineData("vote_rejected", VoteOutcome.Rejected)]
    [InlineData("expired", VoteOutcome.Expired)]
    [InlineData("invalid", VoteOutcome.Invalid)]
    [InlineData("wrong_server", VoteOutcome.WrongServer)]
    [InlineData("already_used", VoteOutcome.AlreadyUsed)]
    public async Task ARefusedTokenTellsThePlayerWhy(string reason, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddRefused("token-1", reason, new FakeVote("501", "Frank", Start, reason == "vote_rejected" ? "rejected" : "counted"));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(outcome, answer.Outcome);
        Assert.DoesNotContain(frank.Wallet, pair => pair.Value != 0);
    }

    [Fact]
    public async Task ATokenOfAnotherPlayerOnTheSameConnectionPaysNothing()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-frank", new FakeVote("501", "Frank", Start));
        api.AddVote("token-ann", new FakeVote("501", "Frank", Start));

        var paid = await VerifyAsync(hotel, frank, "token-frank");
        var shared = await VerifyAsync(hotel, ann, "token-ann");

        Assert.Equal(VoteOutcome.Granted, paid.Outcome);
        Assert.Equal(VoteOutcome.SharedConnection, shared.Outcome);
        Assert.Equal(0, Wallet(ann, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task ASecondTokenOfAPaidVotePaysNothing()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddVote("token-2", new FakeVote("501", "Frank", Start));

        await VerifyAsync(hotel, frank, "token-1");
        var again = await VerifyAsync(hotel, frank, "token-2");

        Assert.Equal(VoteOutcome.AlreadyUsed, again.Outcome);
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(1, (await hotel.Storage.Table<PlayerRow>().GetAsync(frank.Id))!.TotalVotes);
    }

    [Fact]
    public async Task AVoteIdThatPaidBeforePaysNothing()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await hotel.Storage.Table<VoteRow>().UpsertAsync(new VoteRow { VoteId = "501", PlayerId = frank.Id, Username = "Frank", VotedAt = Start.UtcDateTime, Status = "counted", StreakDay = 1, Rewarded = true });
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.AlreadyRewarded, answer.Outcome);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task ATokenOfAVoteThatWasNotCountedCannotPayLater()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start, "pending"));
        api.AddVote("token-2", new FakeVote("501", "Frank", Start));

        var first = await VerifyAsync(hotel, frank, "token-1");
        var later = await VerifyAsync(hotel, frank, "token-2");

        Assert.Equal((VoteOutcome.Pending, VoteOutcome.AlreadyUsed), (first.Outcome, later.Outcome));
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task AnUnusedTokenOfAnotherPlayerShowsTheSharedReason()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("501", "Frank", Start), consumedNow: false);

        var answer = await VerifyAsync(hotel, ann, "token-ann");

        Assert.Equal(VoteOutcome.SharedConnection, answer.Outcome);
        Assert.Equal(0, Wallet(ann, Plus.Plugin.Currency.Credits));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("already_used")]
    public async Task AVoteWithoutAPlayerNameAsksForASetupCheck(string? reason)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        var vote = new FakeVote("501", "", Start);

        if (reason == null) {
            api.AddVote("token-1", vote);
        }
        else {
            api.AddRefused("token-1", reason, vote);
        }

        var answer = await VerifyAsync(hotel, frank, "token-1");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal(VoteOutcome.SetupNeedsCheck, answer.Outcome);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("without a player"));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 votes came back without a player"));
    }

    [Fact]
    public async Task ATokenWithStrangeCharactersNeverReachesHabboRetros()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");

        var answer = await VerifyAsync(hotel, frank, "../../api/v2/server?x=<1>");

        Assert.Equal(VoteOutcome.Invalid, answer.Outcome);
        Assert.Equal(0, api.VerifyCalls);
    }

    [Fact]
    public async Task APlayerWhoVerifiesTooOftenMustWait()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");

        for (var i = 0; i < 5; i++) {
            Assert.Equal(VoteOutcome.Invalid, (await VerifyAsync(hotel, frank, $"unknown-{i}")).Outcome);
        }

        var blocked = await VerifyAsync(hotel, frank, "unknown-5");
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
        var later = await VerifyAsync(hotel, frank, "unknown-6");

        Assert.Equal(VoteOutcome.SlowDown, blocked.Outcome);
        Assert.Equal(VoteOutcome.Invalid, later.Outcome);
        Assert.Equal(6, api.VerifyCalls);
    }

    [Fact]
    public async Task AnErrorOfHabboRetrosPaysNothing()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.FailWith = 500;

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Unreachable, answer.Outcome);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task AMoveOnTheSameHostKeepsTheApiKey()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.RedirectTo = api.Url;

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Granted, answer.Outcome);
        var moved = Assert.Single(api.Requests, request => request.Path == "/moved/api/v2/vote-tokens/verify");
        Assert.Equal(("POST", $"Bearer {FakeHabboRetros.Key}", "token-1"), (moved.Method, moved.Authorization, JsonNode.Parse(moved.Body)!["token"]!.GetValue<string>()));
    }

    [Fact]
    public async Task AMoveToAnotherHostNeverGetsTheApiKey()
    {
        await using var api = new FakeHabboRetros();
        await using var other = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.RedirectTo = other.Url;

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Unreachable, answer.Outcome);
        Assert.DoesNotContain(other.Requests, request => request.Authorization.Contains(FakeHabboRetros.Key) || request.Body.Contains("token-1"));
    }

    [Fact]
    public async Task AWrongApiKeyCountsAsNotSetUp()
    {
        await using var api = new FakeHabboRetros { ExpectedKey = "hrk_other" };
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.NotConfigured, answer.Outcome);
    }

    [Fact]
    public async Task RetryAfterIsRespected()
    {
        await using var api = new FakeHabboRetros { FailWith = 429, RetryAfter = "60" };
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        var limited = await VerifyAsync(hotel, frank, "token-1");
        var calls = api.VerifyCalls;
        var waiting = await VerifyAsync(hotel, ann, "token-2");
        var callsWhileWaiting = api.VerifyCalls;
        api.FailWith = null;
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        var later = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.RateLimited, limited.Outcome);
        Assert.Equal(VoteOutcome.RateLimited, waiting.Outcome);
        Assert.Equal(calls, callsWhileWaiting);
        Assert.Equal(VoteOutcome.Granted, later.Outcome);
    }

    [Fact]
    public async Task TheStreakGrowsWithinTheGraceAndBonusesComeOnTheirDays()
    {
        await using var api = new FakeHabboRetros();
        RewardRow[] rewards = [Credits(1, 10), Currency(2, 5, 5, day: 3), Currency(3, 0, 7, day: 2, repeat: true)];
        await using var hotel = await StartAsync(api, rewards: rewards);
        var frank = await ReadyAsync(hotel, "Frank");
        var at = Start;
        var streaks = new List<(int Streak, string Bonus)>();

        foreach (var hours in new[] { 0, 30, 30, 30, 60, 30 }) {
            await hotel.AdvanceAsync(TimeSpan.FromHours(hours));
            at = at.AddHours(hours);
            api.AddVote($"token-{streaks.Count}", new FakeVote($"{600 + streaks.Count}", "Frank", at));
            var answer = await VerifyAsync(hotel, frank, $"token-{streaks.Count}");
            Assert.Equal(VoteOutcome.Granted, answer.Outcome);
            streaks.Add((answer.Streak, string.Join(",", answer.Bonus.Select(bonus => bonus.Currency))));
        }

        Assert.Equal([(1, ""), (2, "0"), (3, "5"), (4, "0"), (1, ""), (2, "0")], streaks);
        Assert.Equal(60, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(21, Wallet(frank, Plus.Plugin.Currency.Duckets));
        Assert.Equal(5, Wallet(frank, Plus.Plugin.Currency.Diamonds));
        var player = await hotel.Storage.Table<PlayerRow>().GetAsync(frank.Id);
        Assert.Equal((2, 4, 6), (player!.Streak, player.BestStreak, player.TotalVotes));
    }

    [Fact]
    public async Task EachBonusRewardFollowsItsOwnRepeat()
    {
        await using var api = new FakeHabboRetros();
        RewardRow[] rewards = [Credits(1, 10), Currency(2, 0, 7, day: 2, repeat: true), Currency(3, 5, 3, day: 2)];
        await using var hotel = await StartAsync(api, rewards: rewards);
        var frank = await ReadyAsync(hotel, "Frank");
        var bonuses = new List<string>();

        for (var day = 0; day < 4; day++) {
            await hotel.AdvanceAsync(TimeSpan.FromHours(day == 0 ? 0 : 30));
            api.AddVote($"token-{day}", new FakeVote($"{700 + day}", "Frank", Start.AddHours(30 * day)));
            var answer = await VerifyAsync(hotel, frank, $"token-{day}");
            bonuses.Add(string.Join(",", answer.Bonus.Select(bonus => bonus.Currency)));
        }

        Assert.Equal(["", "0,5", "", "0"], bonuses);
        Assert.Equal(14, Wallet(frank, Plus.Plugin.Currency.Duckets));
        Assert.Equal(3, Wallet(frank, Plus.Plugin.Currency.Diamonds));
        var milestone = Assert.Single(LastState(frank).Milestones);
        Assert.Equal([true, false], milestone.Rewards.Select(reward => reward.Repeat));
    }

    [Fact]
    public async Task ABadgeThatThePlayerHasIsNotShownAsNew()
    {
        await using var api = new FakeHabboRetros();
        RewardRow[] rewards = [Credits(1, 10), new() { Id = 2, Day = 0, Kind = "badge", Badge = "VOTE1" }];
        await using var hotel = await StartAsync(api, rewards: rewards);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddVote("token-2", new FakeVote("502", "Frank", Start.AddHours(25)));

        var first = await VerifyAsync(hotel, frank, "token-1");
        await hotel.AdvanceAsync(TimeSpan.FromHours(25));
        var second = await VerifyAsync(hotel, frank, "token-2");

        Assert.Equal([RewardKind.Currency, RewardKind.Badge], first.Rewards.Select(reward => reward.Kind));
        Assert.Equal([RewardKind.Currency], second.Rewards.Select(reward => reward.Kind));
        Assert.Equal(20, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.True((await hotel.Storage.Table<VoteRow>().GetAsync("502"))!.Rewarded);
    }

    [Fact]
    public async Task TheNextVoteTimeComesFromHabboRetros()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var again = Start.AddHours(20).UtcDateTime;
        api.AddVote("token-1", new FakeVote("501", "Frank", Start, ExpiresAt: again));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(again, answer.NextVoteAt);
        Assert.Equal(again, LastState(frank).NextVoteAt);
        Assert.Equal(again, (await hotel.Storage.Table<PlayerRow>().GetAsync(frank.Id))!.NextVoteAt);
    }

    [Fact]
    public async Task ATokenOfUpTo2048CharactersReachesHabboRetros()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var longest = new string('a', 2048);
        api.AddVote(longest, new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, longest);
        var tooLong = await VerifyAsync(hotel, frank, longest + "a");

        Assert.Equal((VoteOutcome.Granted, VoteOutcome.Invalid), (answer.Outcome, tooLong.Outcome));
        Assert.Equal(1, api.VerifyCalls);
    }

    [Fact]
    public async Task AShorterGraceEndsTheStreakSooner()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.GraceHours = 30);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddVote("token-2", new FakeVote("502", "Frank", Start.AddHours(31)));

        await VerifyAsync(hotel, frank, "token-1");
        await hotel.AdvanceAsync(TimeSpan.FromHours(31));
        var second = await VerifyAsync(hotel, frank, "token-2");

        Assert.Equal(1, second.Streak);
    }

    [Fact]
    public async Task TheStateShowsAStreakOnlyWhileItLives()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: [Credits(1, 10), Currency(2, 5, 5, day: 7, repeat: true)]);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");

        await hotel.AdvanceAsync(TimeSpan.FromHours(25));
        await ReloginAsync(hotel, frank);
        var alive = LastState(frank);
        await hotel.AdvanceAsync(TimeSpan.FromHours(30));
        await ReloginAsync(hotel, frank);
        var ended = LastState(frank);

        Assert.Equal((true, 1, 2), (alive.CanVote, alive.Streak, alive.NextDay));
        Assert.Equal((0, 1, 1), (ended.Streak, ended.NextDay, ended.BestStreak));
        Assert.Equal([(-1, 10)], alive.Today.Select(reward => (reward.Currency, reward.Amount)));
        var milestone = Assert.Single(alive.Milestones);
        Assert.Equal((7, true, 5), (milestone.Day, milestone.Rewards.Single().Repeat, milestone.Rewards.Single().Currency));
    }

    [Fact]
    public async Task TheDailyPopupComesOncePerDay()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.PopupDelaySeconds = 5);
        var frank = await ReadyAsync(hotel, "Frank");
        var first = LastState(frank);
        await ReloginAsync(hotel, frank);
        var sameDay = LastState(frank);
        await hotel.AdvanceAsync(TimeSpan.FromDays(1));
        await ReloginAsync(hotel, frank);
        var nextDay = LastState(frank);

        Assert.Equal((true, true, 5), (first.Popup, first.CanVote, first.PopupDelaySeconds));
        Assert.False(sameDay.Popup);
        Assert.True(nextDay.Popup);
    }

    [Theory]
    [InlineData("every_login", true, true)]
    [InlineData("never", false, false)]
    public async Task ThePopupFollowsItsMode(string mode, bool first, bool second)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = mode);
        var frank = await ReadyAsync(hotel, "Frank");
        var one = LastState(frank).Popup;
        await ReloginAsync(hotel, frank);

        Assert.Equal((first, second), (one, LastState(frank).Popup));
    }

    [Fact]
    public async Task APlayerWhoVotedGetsNoPopup()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = "every_login");
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");

        await ReloginAsync(hotel, frank);

        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Popup));
    }

    [Fact]
    public async Task AVoteOnTheWebsiteHidesThePopup()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = "every_login");
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote("rejected"));
        await SettleAsync(hotel, frank);

        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Popup));
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc), LastState(frank).NextVoteAt);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    private static JsonObject WebsiteVote(string status = "counted") => new()
    {
        ["voted"] = true, ["status"] = status, ["vote_id"] = 900, ["voted_at"] = "2026-12-07T08:00:00Z", ["next_vote_at"] = "2026-12-08T08:00:00Z",
    };

    [Fact]
    public async Task AVoteWithoutItsRewardCanBeCollected()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote("pending"));
        await SettleAsync(hotel, frank);
        var before = LastState(frank);
        api.AddVote("token-1", new FakeVote("900", "Frank", new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero)));

        var collected = await VerifyAsync(hotel, frank, "token-1");
        await ReloginAsync(hotel, frank);

        Assert.Equal((false, true), (before.CanVote, before.Collect));
        Assert.Equal(VoteOutcome.Granted, collected.Outcome);
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Fact]
    public async Task APaidWebsiteVoteHasNothingToCollect()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await hotel.LoginAsync("Frank");
        api.CheckReplies[$"{frank.Id.Value}"] = WebsiteVote();
        await hotel.Storage.Table<VoteRow>().UpsertAsync(new VoteRow { VoteId = "900", PlayerId = frank.Id, Username = "Frank", VotedAt = Start.UtcDateTime, Status = "counted", StreakDay = 1, Rewarded = true });

        await hotel.ClientReadyAsync(frank);
        await SettleAsync(hotel, frank);

        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Fact]
    public async Task ARejectedWebsiteVoteHasNothingToCollect()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote("rejected"));
        await SettleAsync(hotel, frank);

        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Fact]
    public async Task TheLoginStateDoesNotWaitForHabboRetros()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        api.HoldChecks();
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote());
        var waited = clock.Elapsed;
        var first = LastState(frank);
        api.ReleaseChecks();
        await SettleAsync(hotel, frank);

        Assert.True(waited < TimeSpan.FromSeconds(1), $"The login waited {waited.TotalMilliseconds} ms.");
        Assert.True(first.CanVote);
        Assert.False(LastState(frank).CanVote);
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc), LastState(frank).NextVoteAt);
    }

    [Fact]
    public async Task ACheckAnswerIsKeptForAFewMinutes()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await SettleAsync(hotel, frank);

        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);
        var soon = api.CheckCalls;
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(6));
        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);

        Assert.Equal((1, 2), (soon, api.CheckCalls));
    }

    [Fact]
    public async Task AFailedCheckPausesChecksForAMinute()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        api.FailWith = 503;
        var frank = await ReadyAsync(hotel, "Frank");
        await SettleAsync(hotel, frank);
        var ann = await ReadyAsync(hotel, "Ann");
        await SettleAsync(hotel, ann);
        var paused = api.CheckCalls;
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(61));
        var bob = await ReadyAsync(hotel, "Bob");
        await SettleAsync(hotel, bob);

        Assert.Equal((1, 2), (paused, api.CheckCalls));
        Assert.True(LastState(ann).CanVote);
    }

    [Fact]
    public async Task ChecksLeaveHalfOfTheCallsOfTheKeyForVerify()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        FakePlayer? last = null;

        for (var i = 0; i < 70; i++) {
            last = await ReadyAsync(hotel, $"Player{i}");
        }

        await SettleAsync(hotel, last!);

        Assert.Equal(60, api.CheckCalls);
    }

    [Fact]
    public async Task VerifyAnswersWithinThreeSecondsWhenHabboRetrosHangs()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await SettleAsync(hotel, frank);
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.HoldVerifies(2);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Unreachable, answer.Outcome);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3.5), $"The verify took {clock.Elapsed.TotalMilliseconds} ms.");
    }

    [Fact]
    public async Task ABubbleTellsThePlayerOnceWhenTheyCanVoteAgain()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");

        await hotel.AdvanceAsync(TimeSpan.FromHours(23));
        var before = frank.Bubbles.Count;
        await hotel.AdvanceAsync(TimeSpan.FromHours(3));

        Assert.Equal(0, before);
        Assert.Single(frank.Bubbles);
        Assert.True(LastState(frank).CanVote);
    }

    [Fact]
    public async Task TheBubbleCanBeSwitchedOff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.BubbleAlert = false);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");

        await hotel.AdvanceAsync(TimeSpan.FromHours(26));

        Assert.Empty(frank.Bubbles);
    }

    [Fact]
    public async Task SnoozeStopsTheBubbleUntilTheClientStartsAgain()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddVote("token-2", new FakeVote("502", "Frank", Start.AddHours(26)));
        await VerifyAsync(hotel, frank, "token-1");

        await hotel.SendFromClientAsync(frank, new SnoozeMessage());
        await hotel.AdvanceAsync(TimeSpan.FromHours(26));
        var snoozed = frank.Bubbles.Count;
        await VerifyAsync(hotel, frank, "token-2");
        await ReloginAsync(hotel, frank);
        await hotel.AdvanceAsync(TimeSpan.FromHours(25));

        Assert.Equal(0, snoozed);
        Assert.Single(frank.Bubbles);
    }

    [Fact]
    public async Task TheCommandOpensTheVoteWindow()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await hotel.EnterRoomAsync(frank, Lobby);

        var said = await hotel.SayAsync(frank, ":habboretros");

        Assert.Equal(ChatOutcome.Command, said.Outcome);
        Assert.Equal(new OpenMessage(WindowView.Vote), frank.Messages[^1]);
    }

    [Fact]
    public async Task OnlyTheSetupKeyOpensTheSetup()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var ann = await ReadyAsync(hotel, "Ann");
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(ann, Lobby);
        await hotel.EnterRoomAsync(boss, Lobby);

        await hotel.SayAsync(ann, ":habboretros setup");
        var annSetup = await hotel.RequestFromClientAsync(ann, new SetupRequest());
        await hotel.SayAsync(boss, ":habboretros setup");
        var bossSetup = await hotel.RequestFromClientAsync(boss, new SetupRequest());

        Assert.Equal(new OpenMessage(WindowView.Vote), ann.Messages.OfType<OpenMessage>().Last());
        Assert.Equal(new SetupAnswer(false, "no_permission", null), annSetup);
        Assert.Equal(new OpenMessage(WindowView.Setup), boss.Messages.OfType<OpenMessage>().Last());
        Assert.True(bossSetup.Ok);
        Assert.Equal(FakeHabboRetros.Slug, bossSetup.Setup!.Slug);
    }

    [Fact]
    public async Task APlayerWithoutTheKeyCannotSaveOrUseTheOwnerCommands()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var ann = await ReadyAsync(hotel, "Ann");
        await hotel.EnterRoomAsync(ann, Lobby);

        var saved = await hotel.RequestFromClientAsync(ann, SaveOf("evil", "hrk_evil_key_0000", "hrus_evil_0000"));
        var tested = await hotel.RequestFromClientAsync(ann, new TestRequest(""));
        await hotel.SayAsync(ann, ":habboretros status");
        await hotel.SayAsync(ann, ":habboretros reload");

        Assert.Equal(new SetupAnswer(false, "no_permission", null), saved);
        Assert.Equal((false, "no_permission"), (tested.Ok, tested.Error));
        Assert.Empty(ann.Whispers);
        var config = await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId);
        Assert.Equal((FakeHabboRetros.Slug, FakeHabboRetros.Key, FakeHabboRetros.Secret), (config!.Slug, config.ApiKey, config.Secret));
    }

    private static SaveRequest SaveOf(string slug, string key, string secret, IReadOnlyList<RewardLine>? rewards = null) =>
        new(slug, key, secret, PopupMode.EveryLogin, 7, OpenIn.Tab, false, 60, false, rewards ?? [Line(0, RewardKind.Currency, currency: -1, amount: 25)]);

    private static RewardLine Line(int day, RewardKind kind, int currency = 0, int amount = 1, int furniId = 0, string furniName = "", string badge = "", int effectId = 0, int effectSeconds = 0, bool repeat = false) =>
        new(day, repeat, kind, currency, amount, furniId, furniName, 0, false, badge, effectId, effectSeconds);

    [Fact]
    public async Task TheOwnerSavesTheSetupAndTheSecretsStayOnTheServer()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, before: hotel => hotel.Rooms.AddDefinition(
            new FurniDefinition(4040, "rare_dragonlamp*1", "Fire Dragon Lamp", FurniKind.Floor, 1404, "default", 1, 1, 1, false, false, false)));
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        var frank = await ReadyAsync(hotel, "Frank");
        RewardLine[] rewards =
        [
            Line(0, RewardKind.Currency, currency: 103, amount: 3),
            Line(0, RewardKind.Furni, furniName: "rare_dragonlamp*1"),
            Line(5, RewardKind.Badge, badge: "VOTE5", repeat: true),
            Line(10, RewardKind.Effect, effectId: 12, effectSeconds: 3600),
        ];

        var saved = await hotel.RequestFromClientAsync(boss, SaveOf("newslug", "hrk_new_key_abcd1234", "hrus_new_secret_zz99", rewards));
        var keptSecrets = await hotel.RequestFromClientAsync(boss, SaveOf("newslug2", "", "", rewards));
        var read = await hotel.RequestFromClientAsync(boss, new SetupRequest());

        Assert.True(saved.Ok);
        Assert.Equal("hrk_••••1234", saved.Setup!.ApiKey);
        Assert.Equal("hrus_••••zz99", saved.Setup.Secret);
        Assert.Equal(("newslug2", "hrk_••••1234", "hrus_••••zz99"), (read.Setup!.Slug, read.Setup.ApiKey, read.Setup.Secret));
        Assert.Equal((PopupMode.EveryLogin, 7, OpenIn.Tab, false, 60, false), (read.Setup.Popup, read.Setup.PopupDelaySeconds, read.Setup.OpenIn, read.Setup.Toolbar, read.Setup.GraceHours, read.Setup.BubbleAlert));
        Assert.True(keptSecrets.Ok);
        var furni = Assert.Single(read.Setup.Rewards, reward => reward.Kind == RewardKind.Furni);
        Assert.Equal((4040, "rare_dragonlamp*1", 1404), (furni.FurniId, furni.FurniName, furni.FurniClientId));

        var config = await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId);
        Assert.Equal(("newslug2", "hrk_new_key_abcd1234", "hrus_new_secret_zz99", "every_login", "tab"), (config!.Slug, config.ApiKey, config.Secret, config.Popup, config.OpenIn));
        var state = LastState(frank);
        Assert.Equal([RewardKind.Currency, RewardKind.Furni], state.Today.Select(reward => reward.Kind));
        Assert.Equal([5, 10], state.Milestones.Select(milestone => milestone.Day));

        string[] secrets = ["hrk_new_key_abcd1234", "hrus_new_secret_zz99", FakeHabboRetros.Key, FakeHabboRetros.Secret];
        var seen = string.Join("\n", boss.Messages.Concat(frank.Messages).Concat<object>([saved, keptSecrets, read])
            .Select(message => JsonSerializer.Serialize(message, message.GetType())));
        Assert.DoesNotContain(secrets, secret => seen.Contains(secret));
    }

    [Theory]
    [InlineData("bad slug!", "hrk_ok_1234", "hrus_ok_1234", 0, "slug")]
    [InlineData("plushotel", "abc_1234", "hrus_ok_1234", 0, "api_key")]
    [InlineData("plushotel", "hrk_ok_1234", "secret", 0, "secret")]
    [InlineData("plushotel", "hrk_ok_1234", "hrus_ok_1234", 1, "reward_day")]
    [InlineData("plushotel", "hrk_ok_1234", "hrus_ok_1234", 366, "reward_day")]
    public async Task TheSetupRefusesWrongValues(string slug, string key, string secret, int day, string error)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        var answer = await hotel.RequestFromClientAsync(boss, SaveOf(slug, key, secret, [Line(day, RewardKind.Currency, currency: -1, amount: 5)]));

        Assert.Equal((false, error), (answer.Ok, answer.Error));
        Assert.Equal(FakeHabboRetros.Slug, (await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId))!.Slug);
    }

    [Fact]
    public async Task TheSetupRefusesAFurniThatTheHotelDoesNotHave()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        var answer = await hotel.RequestFromClientAsync(boss, SaveOf("plushotel", "", "", [Line(0, RewardKind.Furni, furniId: 999999)]));

        Assert.Equal((false, "reward_furni"), (answer.Ok, answer.Error));
    }

    [Fact]
    public async Task TestConnectionShowsTheServerOfTheKey()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        var good = await hotel.RequestFromClientAsync(boss, new TestRequest(""));
        var bad = await hotel.RequestFromClientAsync(boss, new TestRequest("hrk_typed_wrong"));

        Assert.Equal(new ServerInfo("Plus Hotel", "plushotel", "active", 4, 12, 120), good.Server);
        Assert.Equal((false, "bad_key", "Invalid API key."), (bad.Ok, bad.Error, bad.Message));
    }

    [Fact]
    public async Task TestConnectionComparesTheTypedSlug()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        var typed = await hotel.RequestFromClientAsync(boss, new TestRequest("", "plushotel"));
        var other = await hotel.RequestFromClientAsync(boss, new TestRequest("", "otherhotel"));

        Assert.True(typed.Ok);
        Assert.Equal((false, "wrong_slug", "plushotel"), (other.Ok, other.Error, other.Message));
    }

    [Fact]
    public async Task OnlySaveKeepsTheHotelName()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        await hotel.RequestFromClientAsync(boss, new TestRequest("", "plushotel"));
        await ReloginAsync(hotel, boss);
        var afterTest = ((await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId))!.HotelName, LastState(boss).HotelName);
        await hotel.RequestFromClientAsync(boss, SaveOf("plushotel", "", ""));
        var afterSave = ((await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId))!.HotelName, LastState(boss).HotelName);

        Assert.Equal(("", ""), afterTest);
        Assert.Equal(("Plus Hotel", "Plus Hotel"), afterSave);
    }

    [Fact]
    public async Task SaveKeepsNoHotelNameOfAnotherSlug()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);

        var saved = await hotel.RequestFromClientAsync(boss, SaveOf("otherhotel", "", ""));

        Assert.True(saved.Ok);
        Assert.Equal("", (await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId))!.HotelName);
    }

    [Fact]
    public async Task StatusAndReloadTellTheOwner()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        var rewards = hotel.Storage.Table<RewardRow>();
        await rewards.UpsertAsync(Credits(1, 250));

        await hotel.SayAsync(boss, ":habboretros status");
        await hotel.SayAsync(boss, ":habboretros reload");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");

        Assert.Contains("Votes today: 12", boss.Whispers[^2]);
        Assert.Contains("2 rewards", boss.Whispers[^1]);
        Assert.Equal(250, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task TheFirstStartAddsExampleRewards()
    {
        await using var hotel = await FakeHotel.StartAsync<HabboRetrosPlugin>();

        var config = await hotel.Storage.Table<ConfigRow>().GetAsync(ConfigRow.OnlyId);

        Assert.Equal(("https://habboretros.com", "daily", 3, "window", 48), (config!.ApiBase, config.Popup, config.PopupDelaySeconds, config.OpenIn, config.GraceHours));
        Assert.NotEqual(0, await hotel.Storage.Table<RewardRow>().CountAsync());
    }

    /// <summary>Rewards of another player that the hotel refuses every time, as for a badge code that the hotel does not have.</summary>
    private static async Task AddStuckRowsAsync(FakeHotel hotel, int count)
    {
        var stuck = hotel.AddPlayer("Stuck");
        var grants = hotel.Storage.Table<GrantRow>();

        for (var i = 0; i < count; i++) {
            var voteId = $"0{i:D5}";
            await grants.UpsertAsync(Owed(voteId, 0, stuck, "currency", $"vote:{voteId}:1", currency: -1, amount: 0));
        }
    }

    [Fact]
    public async Task ManyStuckRewardsOfOtherPlayersDoNotStopANewVote()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        await AddStuckRowsAsync(hotel, 1001);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Granted, answer.Outcome);
        Assert.Equal([(-1, 100), (0, 10)], answer.Rewards.Select(reward => (reward.Currency, reward.Amount)));
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(["501:0:done", "501:1:done"], await GrantStatesAsync(hotel, frank));
    }

    [Fact]
    public async Task ManyStuckRewardsOfOtherPlayersDoNotStopThePaymentAtLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        await AddStuckRowsAsync(hotel, 1001);
        var frank = await hotel.LoginAsync("Frank");
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 40));

        await hotel.ClientReadyAsync(frank);

        Assert.Equal(40, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(["900:0:done"], await GrantStatesAsync(hotel, frank));
        Assert.True((await hotel.Storage.Table<VoteRow>().GetAsync("900"))!.Rewarded);
    }

    [Fact]
    public async Task ARewardThatTheHotelRefusesEndsAsFailedForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await hotel.LoginAsync("Frank");
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 0), Owed("900", 1, frank, "currency", "vote:900:2", currency: -1, amount: 5));

        await hotel.ClientReadyAsync(frank);
        await ReloginAsync(hotel, frank);

        Assert.Equal(["900:0:failed", "900:1:done"], await GrantStatesAsync(hotel, frank));
        Assert.Equal(5, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.True((await hotel.Storage.Table<VoteRow>().GetAsync("900"))!.Rewarded);
        Assert.Single(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("reward 0 of vote 900") && line.Message.Contains("by hand"));
    }

    [Fact]
    public async Task ARejectedVoteOfTheRealShapeShowsTheCooldownAtOnce()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddRefused("token-1", "vote_rejected", new FakeVote("501", "Frank", Start, "rejected", false));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Rejected, answer.Outcome);
        Assert.Equal((false, Start.UtcDateTime.AddHours(24)), (LastState(frank).CanVote, LastState(frank).NextVoteAt));
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task AUsedTokenEndsCollectUntilTheNextVote()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = "every_login");
        var votedAt = new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote("pending"));
        await SettleAsync(hotel, frank);
        var before = LastState(frank).Collect;
        api.AddRefused("token-1", "already_used", new FakeVote("900", "Frank", votedAt));

        var answer = await VerifyAsync(hotel, frank, "token-1");
        var after = LastState(frank);
        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);

        Assert.True(before);
        Assert.Equal(VoteOutcome.AlreadyUsed, answer.Outcome);
        Assert.Equal((false, false), (after.CanVote, after.Collect));
        Assert.Equal((false, false, false), (LastState(frank).CanVote, LastState(frank).Collect, LastState(frank).Popup));
        Assert.Equal(votedAt.UtcDateTime.AddHours(24), LastState(frank).NextVoteAt);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task ASecondAccountOnASharedConnectionWaitsForTheNextVote()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = "every_login");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddRefused("token-ann", "already_used", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, ann, "token-ann");
        var after = LastState(ann);
        await ReloginAsync(hotel, ann);

        Assert.Equal(VoteOutcome.SharedConnection, answer.Outcome);
        Assert.Equal((false, Start.UtcDateTime.AddHours(24)), (after.CanVote, after.NextVoteAt));
        Assert.Equal((false, false), (LastState(ann).CanVote, LastState(ann).Popup));
    }

    [Fact]
    public async Task AVoteWithoutANameStartsTheCooldown()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.SetupNeedsCheck, answer.Outcome);
        Assert.Equal((false, Start.UtcDateTime.AddHours(24)), (LastState(frank).CanVote, LastState(frank).NextVoteAt));
    }

    [Fact]
    public async Task ACountedVoteThatAnotherAccountUsedIsPaidToItsOwnerAtLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = hotel.AddPlayer("Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("501", "Frank", Start));
        api.AddVote("token-frank", new FakeVote("501", "Frank", Start));

        var shared = await VerifyAsync(hotel, ann, "token-ann");
        await hotel.LoginAsync(frank);
        await hotel.ClientReadyAsync(frank);
        var own = await VerifyAsync(hotel, frank, "token-frank");

        Assert.Equal(VoteOutcome.SharedConnection, shared.Outcome);
        Assert.DoesNotContain(ann.Wallet, pair => pair.Value != 0);
        Assert.Equal((100, 10), (Wallet(frank, Plus.Plugin.Currency.Credits), Wallet(frank, Plus.Plugin.Currency.Duckets)));
        Assert.Equal(VoteOutcome.AlreadyUsed, own.Outcome);
        var row = await hotel.Storage.Table<VoteRow>().GetAsync("501");
        Assert.Equal((frank.Id, "Frank", "counted", true), (row!.PlayerId, row.Username, row.Status, row.Rewarded));
        Assert.Equal((1, false), (LastState(frank).Streak, LastState(frank).CanVote));
    }

    [Fact]
    public async Task ACountedVoteThatAnotherAccountUsedIsPaidToItsOwnerAtOnce()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("501", "Frank", Start));

        var shared = await VerifyAsync(hotel, ann, "token-ann");

        Assert.Equal(VoteOutcome.SharedConnection, shared.Outcome);
        Assert.Equal(0, Wallet(ann, Plus.Plugin.Currency.Credits));
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.False(LastState(frank).CanVote);
    }

    [Fact]
    public async Task AUsedVoteOfANameThatTheHotelDoesNotKnowIsKeptForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("501", "Ghost", Start));

        var shared = await VerifyAsync(hotel, ann, "token-ann");

        Assert.Equal(VoteOutcome.SharedConnection, shared.Outcome);
        Assert.Null(await hotel.Storage.Table<VoteRow>().GetAsync("501"));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("Ghost"));
        Assert.Equal(["Ghost:review"], await AttemptsAsync(hotel));
    }

    [Fact]
    public async Task ACheckWithoutASureAnswerIsKeptForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.HoldVerifies(int.MaxValue);

        var lost = await VerifyAsync(hotel, frank, "token-1");
        api.ReleaseVerifies();
        await WaitUntilAsync(() => api.WasUsed("501"), "the vote to be used");
        var again = await VerifyAsync(hotel, frank, "token-1");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal(VoteOutcome.Unreachable, lost.Outcome);
        Assert.Equal(VoteOutcome.StaffCheck, again.Outcome);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 vote checks did not get a sure answer"));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("Frank") && line.Message.Contains("may have counted"));
    }

    [Fact]
    public async Task ASureAnswerLeavesNothingForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddRefused("token-2", "expired");

        await VerifyAsync(hotel, frank, "token-1");
        await VerifyAsync(hotel, frank, "token-2");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.DoesNotContain(boss.Whispers, whisper => whisper.Contains("sure answer"));
        Assert.Equal(0, await hotel.Storage.Table<AttemptRow>().CountAsync());
    }

    [Fact]
    public async Task AVoteThatCannotBeSavedIsKeptForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("v" + new string('x', 64), "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal(VoteOutcome.StaffCheck, answer.Outcome);
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 vote checks did not get a sure answer"));
    }

    [Fact]
    public async Task ACheckThatStoppedHalfwayIsShownToStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var attempts = hotel.Storage.Table<AttemptRow>();
        await attempts.UpsertAsync(new AttemptRow { TokenHash = new string('a', 64), PlayerId = boss.Id, Username = "Boss", At = Start.UtcDateTime.AddMinutes(-2), State = AttemptRow.Open });

        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 vote checks did not get a sure answer"));
    }

    [Fact]
    public async Task TwoSlowChecksDoNotWaitForEachOther()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-frank", new FakeVote("501", "Frank", Start));
        api.AddVote("token-ann", new FakeVote("502", "Ann", Start));
        api.HoldVerifies(2);

        await hotel.SendFromClientAsync(frank, new VerifyMessage("token-frank"));
        await hotel.SendFromClientAsync(ann, new VerifyMessage("token-ann"));
        await DrainChecksAsync(hotel, frank);

        Assert.Equal(VoteOutcome.Granted, frank.Messages.OfType<VerifyAnswer>().Single().Outcome);
        Assert.Equal(VoteOutcome.Granted, ann.Messages.OfType<VerifyAnswer>().Single().Outcome);
    }

    [Fact]
    public async Task TheLongerWaitOfHabboRetrosIsKept()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var checks = hotel.Services.GetRequiredService<WebsiteChecks>();
        api.FailWith = 429;
        api.RetryAfters.Enqueue("120");
        api.RetryAfters.Enqueue("30");
        api.HoldChecks();
        var frank = await ReadyAsync(hotel, "Frank");
        await WaitUntilAsync(() => api.CheckCalls == 1, "the first check");
        var ann = await ReadyAsync(hotel, "Ann");
        await WaitUntilAsync(() => api.CheckCalls == 2, "the second check");

        api.ReleaseOneCheck();
        await WaitUntilAsync(() => api.Answered == 1, "the first answer");
        api.ReleaseOneCheck();
        await checks.IdleAsync();
        await hotel.AdvanceAsync(TimeSpan.FromSeconds(60));
        api.FailWith = null;
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.RateLimited, answer.Outcome);
        Assert.Equal(0, api.VerifyCalls);
    }

    [Fact]
    public async Task AnErrorTextOfHabboRetrosNeverReachesTheOwner()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        api.FailWith = 500;
        api.FailMessage = "Database error near hrk_leaked_secret_1234";

        var tested = await hotel.RequestFromClientAsync(boss, new TestRequest(""));
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.DoesNotContain("hrk_leaked", tested.Message);
        Assert.Contains("500", tested.Message);
        Assert.DoesNotContain(boss.Whispers, whisper => whisper.Contains("hrk_leaked"));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("500"));
    }

    [Fact]
    public async Task EachLoginHasItsOwnSession()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var first = LastState(frank).Session;
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");
        var sameLogin = LastState(frank).Session;

        await ReloginAsync(hotel, frank);

        Assert.NotEqual("", first);
        Assert.Equal(first, sameLogin);
        Assert.NotEqual(first, LastState(frank).Session);
    }

    private static string HashOf(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>The checks that wait for staff, as <c>player name:state</c>.</summary>
    private static async Task<IReadOnlyList<string>> AttemptsAsync(FakeHotel hotel)
    {
        var table = hotel.Storage.Table<AttemptRow>();

        return (await table.WhereAsync(row => row.State, AttemptRow.Open, 100)).Concat(await table.WhereAsync(row => row.State, AttemptRow.Review, 100))
            .Select(row => $"{row.Username}:{row.State}").ToList();
    }

    /// <summary>A check of the token that started before the emulator stopped, so its answer never came.</summary>
    private static async Task CutOffCheckAsync(FakeHotel hotel, FakePlayer player, string token) =>
        await hotel.Storage.Table<AttemptRow>().UpsertAsync(new AttemptRow { TokenHash = HashOf(token), PlayerId = player.Id, Username = player.Name, At = Start.UtcDateTime.AddMinutes(-5) });

    /// <summary>Lets the checks run, also those that wait for another check, until each player has this many answers.</summary>
    private static async Task DrainAnswersAsync(FakeHotel hotel, int count, params FakePlayer[] players)
    {
        for (var round = 0; round < 10 && players.Any(player => player.Messages.OfType<VerifyAnswer>().Count() < count); round++) {
            await DrainChecksAsync(hotel, players[0]);
        }
    }

    [Theory]
    [InlineData(429, VoteOutcome.RateLimited)]
    [InlineData(401, VoteOutcome.NotConfigured)]
    [InlineData(403, VoteOutcome.NotConfigured)]
    [InlineData(404, VoteOutcome.NotConfigured)]
    [InlineData(422, VoteOutcome.Invalid)]
    [InlineData(400, VoteOutcome.Invalid)]
    [InlineData(500, VoteOutcome.Unreachable)]
    public async Task ARefusedRetryKeepsTheVoteForStaff(int status, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros { RetryAfter = "0" };
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddRefused("token-1", "already_used", new FakeVote("501", "Frank", Start));
        api.FailNextVerifies.Enqueue(500);
        api.FailNextVerifies.Enqueue(status);

        var lost = await VerifyAsync(hotel, frank, "token-1");
        var refused = await VerifyAsync(hotel, frank, "token-1");
        var kept = await AttemptsAsync(hotel);
        var used = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal((VoteOutcome.Unreachable, outcome, VoteOutcome.StaffCheck), (lost.Outcome, refused.Outcome, used.Outcome));
        Assert.Equal(["Frank:review"], kept);
        Assert.Equal(["Frank:review"], await AttemptsAsync(hotel));
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Theory]
    [InlineData("invalid", VoteOutcome.Invalid)]
    [InlineData("expired", VoteOutcome.Expired)]
    [InlineData("wrong_server", VoteOutcome.WrongServer)]
    public async Task ATokenThatHabboRetrosForgotKeepsTheVoteForStaff(string reason, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddRefused("token-1", reason);
        api.FailNextVerifies.Enqueue(500);

        await VerifyAsync(hotel, frank, "token-1");
        var later = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(outcome, later.Outcome);
        Assert.Equal(["Frank:review"], await AttemptsAsync(hotel));
    }

    [Theory]
    [InlineData("counted", null, VoteOutcome.Granted)]
    [InlineData("pending", null, VoteOutcome.Pending)]
    [InlineData("rejected", "vote_rejected", VoteOutcome.Rejected)]
    public async Task ASureAnswerEndsTheStaffCheck(string status, string? reason, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var vote = new FakeVote("501", "Frank", Start, status, status == "counted");

        if (reason == null) {
            api.AddVote("token-1", vote);
        }
        else {
            api.AddRefused("token-1", reason, vote);
        }

        api.FailNextVerifies.Enqueue(500);

        await VerifyAsync(hotel, frank, "token-1");
        var before = await AttemptsAsync(hotel);
        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(["Frank:review"], before);
        Assert.Equal(outcome, answer.Outcome);
        Assert.Empty(await AttemptsAsync(hotel));
    }

    [Fact]
    public async Task AUsedTokenOfACutOffCheckGoesToStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await ReadyAsync(hotel, "Frank");
        await CutOffCheckAsync(hotel, frank, "token-1");
        api.AddRefused("token-1", "already_used", new FakeVote("501", "Frank", Start));

        var answer = await VerifyAsync(hotel, frank, "token-1");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal(VoteOutcome.StaffCheck, answer.Outcome);
        Assert.Equal(["Frank:review"], await AttemptsAsync(hotel));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 vote checks did not get a sure answer"));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("Frank") && line.Message.Contains("by hand"));
    }

    [Fact]
    public async Task ARateLimitAfterACutOffCheckKeepsTheVoteForStaff()
    {
        await using var api = new FakeHabboRetros { FailWith = 429 };
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await CutOffCheckAsync(hotel, frank, "token-1");

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.RateLimited, answer.Outcome);
        Assert.Single(await AttemptsAsync(hotel));
    }

    [Fact]
    public async Task AUsedTokenOfASavedVoteLeavesNothingForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, frank, "token-1");
        await CutOffCheckAsync(hotel, frank, "token-1");

        var again = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.AlreadyUsed, again.Outcome);
        Assert.Empty(await AttemptsAsync(hotel));
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task TheSameTokenTwiceAtOncePaysOnceAndLeavesNothingForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.HoldVerifies(int.MaxValue);

        await hotel.SendFromClientAsync(frank, new VerifyMessage("token-1"));
        await hotel.SendFromClientAsync(frank, new VerifyMessage("token-1"));
        await hotel.SendFromClientAsync(ann, new VerifyMessage("token-1"));
        api.ReleaseVerifies();
        await DrainAnswersAsync(hotel, 1, frank, ann);

        Assert.Equal(VoteOutcome.Granted, frank.Messages.OfType<VerifyAnswer>().First().Outcome);
        Assert.Equal(VoteOutcome.SharedConnection, ann.Messages.OfType<VerifyAnswer>().Single().Outcome);
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Empty(await AttemptsAsync(hotel));
    }

    [Fact]
    public async Task ALostAnswerStaysForStaffWhenTheSameTokenIsCheckedTwiceAtOnce()
    {
        await using var api = new FakeHabboRetros { RetryAfter = "0" };
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.FailNextVerifies.Enqueue(500);
        api.FailNextVerifies.Enqueue(429);
        api.HoldVerifies(int.MaxValue);

        await hotel.SendFromClientAsync(frank, new VerifyMessage("token-1"));
        await hotel.SendFromClientAsync(ann, new VerifyMessage("token-1"));
        api.ReleaseVerifies();
        await DrainAnswersAsync(hotel, 1, frank, ann);

        Assert.Equal(["Frank:review"], await AttemptsAsync(hotel));
    }

    [Theory]
    [InlineData(422)]
    [InlineData(400)]
    public async Task ARefusedRequestOfAFreshTokenLeavesNothingForStaff(int status)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.FailNextVerifies.Enqueue(status);

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal(VoteOutcome.Invalid, answer.Outcome);
        Assert.Empty(await AttemptsAsync(hotel));
        Assert.DoesNotContain(hotel.Log, line => line.Message.Contains("may have counted"));
    }

    [Fact]
    public async Task AVoteOfAnotherAccountThatCannotBeSavedIsKeptForStaffWithItsOwner()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = hotel.AddPlayer("Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("v" + new string('x', 64), "Frank", Start));

        var first = await VerifyAsync(hotel, ann, "token-ann");
        var again = await VerifyAsync(hotel, ann, "token-ann");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal((VoteOutcome.SharedConnection, VoteOutcome.SharedConnection), (first.Outcome, again.Outcome));
        var row = Assert.Single(await hotel.Storage.Table<AttemptRow>().WhereAsync(row => row.State, AttemptRow.Review, 10));
        Assert.Equal(("Frank", frank.Id), (row.Username, row.PlayerId));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("1 vote checks did not get a sure answer"));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("Frank") && line.Message.Contains("by hand"));
    }

    [Fact]
    public async Task ALostVoteOfAnotherAccountIsKeptForStaffWithItsOwner()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = hotel.AddPlayer("Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddRefused("token-ann", "already_used", new FakeVote("501", "Frank", Start));
        api.FailNextVerifies.Enqueue(500);

        await VerifyAsync(hotel, ann, "token-ann");
        var again = await VerifyAsync(hotel, ann, "token-ann");

        Assert.Equal(VoteOutcome.SharedConnection, again.Outcome);
        var row = Assert.Single(await hotel.Storage.Table<AttemptRow>().WhereAsync(row => row.State, AttemptRow.Review, 10));
        Assert.Equal(("Frank", frank.Id), (row.Username, row.PlayerId));
    }

    private static readonly RewardRow[] WithEffect = [Credits(1, 100), new() { Id = 2, Kind = "effect", Amount = 1, EffectId = 12, EffectSeconds = 600 }];

    /// <summary>Ann brings in the vote of Frank while Frank is offline, so the hotel owes him the credits and the effect.</summary>
    private static async Task<FakePlayer> OweOfflineOwnerAsync(FakeHotel hotel, FakeHabboRetros api)
    {
        var frank = hotel.AddPlayer("Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-ann", new FakeVote("501", "Frank", Start));
        await VerifyAsync(hotel, ann, "token-ann");

        return frank;
    }

    [Fact]
    public async Task AnEffectOfAnOfflineOwnerIsGivenOnceAtTheNextLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: WithEffect);
        var frank = await OweOfflineOwnerAsync(hotel, api);

        await hotel.LoginAsync(frank);
        await hotel.ClientReadyAsync(frank);
        await ReloginAsync(hotel, frank);

        Assert.Equal(12, Assert.Single(frank.Effects).EffectId);
        Assert.Equal(["501:0:done", "501:1:done"], await GrantStatesAsync(hotel, frank));
        Assert.True((await hotel.Storage.Table<VoteRow>().GetAsync("501"))!.Rewarded);
    }

    /// <summary>Passes the calls of an interface on, except those that the test answers itself.</summary>
    public class Intercept<T> : DispatchProxy where T : class
    {
        private T _inner = null!;
        private Func<MethodInfo, object?> _answer = null!;

        public static T Of(T inner, Func<MethodInfo, object?> answer)
        {
            var proxy = Create<T, Intercept<T>>();
            ((Intercept<T>)(object)proxy)._inner = inner;
            ((Intercept<T>)(object)proxy)._answer = answer;

            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? arguments) => _answer(method!) ?? method!.Invoke(_inner, arguments);
    }

    [Fact]
    public async Task AnEffectWhoseCallWasCutOffIsNeverGivenAgain()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: WithEffect);
        var frank = await OweOfflineOwnerAsync(hotel, api);
        await hotel.LoginAsync(frank);
        var real = hotel.Services.GetRequiredService<IPlayers>();
        var actions = Intercept<IPlayerActions>.Of(real.Actions, method => method.Name == nameof(IPlayerActions.GiveEffectAsync) ? throw new OperationCanceledException("The emulator stopped.") : null);
        var players = Intercept<IPlayers>.Of(real, method => method.Name == "get_Actions" ? actions : null);
        var cutOff = ActivatorUtilities.CreateInstance<Votes>(hotel.Services, players);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await cutOff.PayOwedAsync(frank));
        await hotel.ClientReadyAsync(frank);

        Assert.Empty(frank.Effects);
        Assert.Equal(["501:0:done", "501:1:failed"], await GrantStatesAsync(hotel, frank));
        Assert.Contains(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("effect 12") && line.Message.Contains("by hand"));
    }

    [Fact]
    public async Task AnEffectForAPlayerWhoJustLeftIsGivenAtTheNextLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: WithEffect);
        var frank = await OweOfflineOwnerAsync(hotel, api);

        await hotel.Services.GetRequiredService<Votes>().PayOwedAsync(frank);
        await hotel.LoginAsync(frank);
        await hotel.ClientReadyAsync(frank);

        Assert.Equal(12, Assert.Single(frank.Effects).EffectId);
        Assert.Equal(["501:0:done", "501:1:done"], await GrantStatesAsync(hotel, frank));
    }

    [Fact]
    public async Task AnEffectWhoseMarkCouldNotBeSavedIsGivenAtTheNextLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: WithEffect);
        var frank = await OweOfflineOwnerAsync(hotel, api);
        await hotel.LoginAsync(frank);
        var real = hotel.Services.GetRequiredService<IStorage>();
        var writes = 0;
        var grants = Intercept<ITable<GrantRow>>.Of(real.Table<GrantRow>(), method =>
            method.Name == nameof(ITable<GrantRow>.UpsertAsync) && ++writes == 2 ? throw new PluginCallException(CallError.Unavailable, "The database is away.") : null);
        var storage = Intercept<IStorage>.Of(real, method => method.Name == nameof(IStorage.Table) && method.GetGenericArguments()[0] == typeof(GrantRow) ? grants : null);

        await ActivatorUtilities.CreateInstance<Votes>(hotel.Services, storage).PayOwedAsync(frank);
        var before = await GrantStatesAsync(hotel, frank);
        await hotel.ClientReadyAsync(frank);

        Assert.Equal(["501:0:done", "501:1:due"], before);
        Assert.Equal(12, Assert.Single(frank.Effects).EffectId);
        Assert.Equal(["501:0:done", "501:1:done"], await GrantStatesAsync(hotel, frank));
    }

    [Fact]
    public async Task ARewardWhoseKeyWasUsedWithoutProofGoesToStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await hotel.LoginAsync("Frank");
        var players = hotel.Services.GetRequiredService<IPlayers>();
        await players.Actions.GiveCurrencyAsync(frank.Id, Plus.Plugin.Currency.Credits, 40, OnceKey.Forever("vote:900:1"));
        await players.Actions.GiveBadgeAsync(frank.Id, "ACH_Test1", OnceKey.Forever("badge:vote"));
        await OweAsync(hotel, frank, "900", Owed("900", 0, frank, "currency", "vote:900:1", currency: -1, amount: 40), Owed("900", 1, frank, "badge", "badge:vote", badge: "ACH_Test1"));

        await hotel.ClientReadyAsync(frank);
        await OweAsync(hotel, frank, "901", Owed("901", 0, frank, "badge", "badge:vote", badge: "ACH_Test1"));
        await ReloginAsync(hotel, frank);
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal(["900:0:unsure", "900:1:unsure", "901:0:done"], await GrantStatesAsync(hotel, frank));
        Assert.Equal(40, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Single(hotel.Log, line => line.Level == PluginLogLevel.Warning && line.Message.Contains("reward 0 of vote 900"));
        Assert.Contains(boss.Whispers, whisper => whisper.Contains("2 rewards of votes may be missing"));
    }

    [Fact]
    public async Task ASavedVoteEndsItsCheckInTheSameSave()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await CutOffCheckAsync(hotel, frank, "token-1");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        var real = hotel.Services.GetRequiredService<IPlayers>();
        IReadOnlyList<string>? atPayment = null;
        var actions = Intercept<IPlayerActions>.Of(real.Actions, method =>
        {
            atPayment ??= AttemptsAsync(hotel).GetAwaiter().GetResult();

            return null;
        });
        var players = Intercept<IPlayers>.Of(real, method => method.Name == "get_Actions" ? actions : null);
        var votes = ActivatorUtilities.CreateInstance<Votes>(hotel.Services, players);

        await votes.StartAsync(frank, "token-1");
        await votes.IdleAsync();
        await hotel.RequestFromClientAsync(frank, new LinkRequest());

        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Empty(atPayment!);
    }

    [Fact]
    public async Task ALateWebsiteAnswerDoesNotBringBackARejectedVote()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        await SettleAsync(hotel, boss);
        api.HoldChecks();
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote());
        var vote = new FakeVote("900", "Frank", new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero), "rejected", false);
        api.AddRefused("token-1", "vote_rejected", vote);

        await VerifyAsync(hotel, frank, "token-1");
        api.ReleaseChecks();
        await SettleAsync(hotel, frank);
        var late = LastState(frank).Collect;
        await hotel.SayAsync(boss, ":habboretros reload");

        Assert.False(late);
        Assert.False(LastState(frank).Collect);
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    [Fact]
    public async Task APendingVoteThatIsRejectedLaterHasNothingToCollect()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var (boss, frank) = await WaitingRewardAsync(hotel, api);
        var at = new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);
        api.AddVote("token-1", new FakeVote("900", "Frank", at, "pending", false));
        api.AddRefused("token-2", "vote_rejected", new FakeVote("900", "Frank", at, "rejected", false));

        await VerifyAsync(hotel, frank, "token-1");
        await VerifyAsync(hotel, frank, "token-2");

        Assert.Equal("rejected", (await hotel.Storage.Table<VoteRow>().GetAsync("900"))!.Status);
    }

    private static async Task<(FakePlayer Boss, FakePlayer Frank)> WaitingRewardAsync(FakeHotel hotel, FakeHabboRetros api)
    {
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote("pending"));
        await SettleAsync(hotel, frank);
        Assert.Equal((false, true), (LastState(frank).CanVote, LastState(frank).Collect));

        return (boss, frank);
    }

    [Fact]
    public async Task CollectRewardStaysAfterASaveAndAReload()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var (boss, frank) = await WaitingRewardAsync(hotel, api);

        await hotel.SayAsync(boss, ":habboretros reload");
        var reloaded = LastState(frank);
        await hotel.RequestFromClientAsync(boss, SaveOf(FakeHabboRetros.Slug, "", ""));
        var saved = LastState(frank);

        Assert.Equal((false, true), (reloaded.CanVote, reloaded.Collect));
        Assert.Equal((false, true), (saved.CanVote, saved.Collect));
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc), saved.NextVoteAt);
    }

    [Fact]
    public async Task CollectRewardEndsWhenTheConnectionChanges()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var (boss, frank) = await WaitingRewardAsync(hotel, api);

        await hotel.RequestFromClientAsync(boss, SaveOf("other-hotel", "", ""));

        Assert.Equal((true, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Fact]
    public async Task CollectRewardEndsAtTheNextVoteTime()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var (boss, frank) = await WaitingRewardAsync(hotel, api);

        await hotel.AdvanceAsync(TimeSpan.FromHours(21));
        await hotel.SayAsync(boss, ":habboretros reload");

        Assert.Equal((true, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Theory]
    [InlineData("counted", null)]
    [InlineData("counted", "already_used")]
    [InlineData("rejected", "vote_rejected")]
    public async Task CollectRewardEndsWhenTheVoteSettles(string status, string? reason)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var (boss, frank) = await WaitingRewardAsync(hotel, api);
        var vote = new FakeVote("900", "Frank", new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero), status, status == "counted");

        if (reason == null) {
            api.AddVote("token-1", vote);
        }
        else {
            api.AddRefused("token-1", reason, vote);
        }

        await VerifyAsync(hotel, frank, "token-1");
        var settled = LastState(frank);
        await hotel.SayAsync(boss, ":habboretros reload");

        Assert.Equal((false, false), (settled.CanVote, settled.Collect));
        Assert.Equal((false, false), (LastState(frank).CanVote, LastState(frank).Collect));
    }

    [Fact]
    public async Task AnOldStreakTimeBelowThirtyHoursIsRaised()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.GraceHours = 24);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", new FakeVote("501", "Frank", Start));
        api.AddVote("token-2", new FakeVote("502", "Frank", Start.AddHours(29)));

        await VerifyAsync(hotel, frank, "token-1");
        await hotel.AdvanceAsync(TimeSpan.FromHours(29));
        var second = await VerifyAsync(hotel, frank, "token-2");
        var shown = await hotel.RequestFromClientAsync(boss, new SetupRequest());
        var saved = await hotel.RequestFromClientAsync(boss, SaveOf(FakeHabboRetros.Slug, "", "") with { GraceHours = 24 });

        Assert.Equal(2, second.Streak);
        Assert.Equal(30, shown.Setup!.GraceHours);
        Assert.Equal(30, saved.Setup!.GraceHours);
    }

    [Fact]
    public async Task AVoteSignedWithThePlayerIdPaysAlsoAfterARename()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-1", new FakeVote("501", $"{frank.Id.Value}", Start));

        var other = await VerifyAsync(hotel, ann, "token-1");
        var own = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal((VoteOutcome.SharedConnection, VoteOutcome.AlreadyUsed), (other.Outcome, own.Outcome));
        Assert.Equal((100, 0), (Wallet(frank, Plus.Plugin.Currency.Credits), Wallet(ann, Plus.Plugin.Currency.Credits)));
        Assert.Equal("Frank", (await hotel.Storage.Table<VoteRow>().GetAsync("501"))!.Username);
    }

    [Fact]
    public async Task AVoteWithDigitsIsAlwaysAPlayerIdAndNeverAName()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        var digits = await ReadyAsync(hotel, $"{frank.Id.Value}");
        api.AddVote("token-1", new FakeVote("501", $"{frank.Id.Value}", Start));

        var answer = await VerifyAsync(hotel, digits, "token-1");

        Assert.Equal(VoteOutcome.SharedConnection, answer.Outcome);
        Assert.Equal((100, 0), (Wallet(frank, Plus.Plugin.Currency.Credits), Wallet(digits, Plus.Plugin.Currency.Credits)));
    }

    [Theory]
    [InlineData("987654")]
    [InlineData("99999999999999999999")]
    public async Task AVoteOfAnUnknownPlayerIdIsKeptForStaff(string user)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var ann = await ReadyAsync(hotel, "Ann");
        api.AddVote("token-1", new FakeVote("501", user, Start));

        var answer = await VerifyAsync(hotel, ann, "token-1");

        Assert.Equal(VoteOutcome.SharedConnection, answer.Outcome);
        Assert.Equal([$"{user}:review"], await AttemptsAsync(hotel));
    }

    [Fact]
    public async Task AMissedVoteIsPaidOnceAtTheNextLogin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, config => config.Popup = "every_login");
        var frank = await WithWebsiteVoteAsync(hotel, api, "Frank", WebsiteVote());
        await SettleAsync(hotel, frank);
        var first = LastState(frank);
        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);
        await hotel.AdvanceAsync(TimeSpan.FromMinutes(6));
        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);
        api.AddVote("token-1", new FakeVote("900", $"{frank.Id.Value}", new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero)));
        var late = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal((false, false, 1), (first.CanVote, first.Collect, first.Streak));
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc), first.NextVoteAt);
        Assert.Equal(VoteOutcome.AlreadyRewarded, late.Outcome);
        Assert.Equal((100, 10), (Wallet(frank, Plus.Plugin.Currency.Credits), Wallet(frank, Plus.Plugin.Currency.Duckets)));
        Assert.Single(frank.Bubbles, bubble => bubble.Text.Contains("reward"));
        var row = await hotel.Storage.Table<VoteRow>().GetAsync("900");
        Assert.Equal((frank.Id, "counted", new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc), true), (row!.PlayerId, row.Status, row.VotedAt, row.Rewarded));
        Assert.All(api.Requests.Where(request => request.Path == "/api/v2/votes/check"), request => Assert.DoesNotContain("ip=", request.Query));
    }

    [Fact]
    public async Task AMissedVoteIsPaidWhenThePlayerComesBackWithinMinutes()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await hotel.Services.GetRequiredService<WebsiteChecks>().IdleAsync();
        await hotel.RequestFromClientAsync(frank, new LinkRequest());
        api.CheckReplies[$"{frank.Id.Value}"] = WebsiteVote();

        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);

        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.Equal(2, api.CheckCalls);
    }

    [Fact]
    public async Task AVoteWhoseAnswerWasLostIsPaidAtTheNextLoginAndLeavesNothingForStaff()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        await SettleAsync(hotel, frank);
        api.AddRefused("token-1", "already_used", new FakeVote("900", $"{frank.Id.Value}", Start));
        api.FailNextVerifies.Enqueue(500);
        await VerifyAsync(hotel, frank, "token-1");
        var again = await VerifyAsync(hotel, frank, "token-1");
        var before = await AttemptsAsync(hotel);
        api.CheckReplies[$"{frank.Id.Value}"] = new JsonObject
        {
            ["voted"] = true, ["status"] = "counted", ["vote_id"] = 900, ["voted_at"] = "2026-12-07T12:00:00Z", ["next_vote_at"] = "2026-12-08T12:00:00Z",
        };

        await hotel.AdvanceAsync(TimeSpan.FromMinutes(6));
        await ReloginAsync(hotel, frank);
        await SettleAsync(hotel, frank);

        Assert.Equal(VoteOutcome.StaffCheck, again.Outcome);
        Assert.Equal(["Frank:review"], before);
        Assert.Empty(await AttemptsAsync(hotel));
        Assert.Equal(100, Wallet(frank, Plus.Plugin.Currency.Credits));
    }

    private static FakeVote TestVote(string id, string user) => new(id, user, Start, Test: true);

    [Fact]
    public async Task ATestVotePaysTheRewardsAndChangesNothingElse()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api, rewards: [.. EveryVote, Credits(3, 500, day: 2)]);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        api.AddVote("token-1", TestVote("-1934726051", $"{boss.Id.Value}"));
        api.AddVote("token-2", TestVote("-77", $"{boss.Id.Value}"));
        api.AddVote("token-3", new FakeVote("501", $"{boss.Id.Value}", Start));

        var test = await VerifyAsync(hotel, boss, "token-1");
        var second = await VerifyAsync(hotel, boss, "token-2");
        var after = LastState(boss);
        var real = await VerifyAsync(hotel, boss, "token-3");

        Assert.Equal((VoteOutcome.Granted, true, 0), (test.Outcome, test.Test, test.Streak));
        Assert.Equal([100, 10], test.Rewards.Select(reward => reward.Amount));
        Assert.Empty(test.Bonus);
        Assert.Equal((VoteOutcome.Granted, true), (second.Outcome, second.Test));
        Assert.Equal((true, 0), (after.CanVote, after.Streak));
        Assert.Equal((VoteOutcome.Granted, false, 1), (real.Outcome, real.Test, real.Streak));
        Assert.Equal(300, Wallet(boss, Plus.Plugin.Currency.Credits));
        Assert.Equal(1, (await hotel.Storage.Table<PlayerRow>().GetAsync(boss.Id))!.TotalVotes);
        Assert.Equal(("test", true), ((await hotel.Storage.Table<VoteRow>().GetAsync("-1934726051"))!.Status, (await hotel.Storage.Table<VoteRow>().GetAsync("-1934726051"))!.Rewarded));
    }

    [Theory]
    [InlineData("", VoteOutcome.SetupNeedsCheck)]
    [InlineData("987654", VoteOutcome.SharedConnection)]
    public async Task ATestVoteForAnotherPlayerPaysNobodyAndStartsNoCooldown(string user, VoteOutcome outcome)
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        api.AddVote("token-1", TestVote("-5", user));

        var answer = await VerifyAsync(hotel, boss, "token-1");
        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Equal((outcome, true), (answer.Outcome, answer.Test));
        Assert.True(LastState(boss).CanVote);
        Assert.Equal(0, Wallet(boss, Plus.Plugin.Currency.Credits));
        Assert.Empty(await AttemptsAsync(hotel));
        Assert.DoesNotContain(boss.Whispers, whisper => whisper.Contains("without a player"));
    }

    [Fact]
    public async Task ATestVotePaysOnlyARankThatMaySetUpThePlugin()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var frank = await ReadyAsync(hotel, "Frank");
        api.AddVote("token-1", TestVote("-5", $"{frank.Id.Value}"));

        var answer = await VerifyAsync(hotel, frank, "token-1");

        Assert.Equal((VoteOutcome.Invalid, true), (answer.Outcome, answer.Test));
        Assert.Equal(0, Wallet(frank, Plus.Plugin.Currency.Credits));
        Assert.True(LastState(frank).CanVote);
    }

    [Fact]
    public async Task StatusShowsAHotelThatIsUnderReviewWithoutARank()
    {
        await using var api = new FakeHabboRetros();
        await using var hotel = await StartAsync(api);
        var boss = (await ReadyAsync(hotel, "Boss")).Grant(Permissions.Setup);
        await hotel.EnterRoomAsync(boss, Lobby);
        api.ServerReply["server"]!["status"] = "pending";
        api.ServerReply["rank"] = null;

        await hotel.SayAsync(boss, ":habboretros status");

        Assert.Contains(boss.Whispers, whisper => whisper.Contains("is pending. Rank: none."));
    }
}
