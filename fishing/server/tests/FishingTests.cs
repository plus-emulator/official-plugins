using System.Reflection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Fishing.Tests;

public sealed class FishingTests
{
    private const int Rod = 158;
    private const int Seasonal = 104;

    private static readonly RoomInfo Lake = new(new RoomId(7), "Lake", new PlayerId(900), "Owner");
    private static readonly Tile Shore = new(3, 4);
    private static readonly Tile Field = new(0, 0);

    private static Fish Perch => new()
    {
        Id = 50, Name = "Test Perch", Rarity = Rarity.Common, Chance = 10, MinGrams = 300, MaxGrams = 300, Price = 7, Currency = -1, Difficulty = 2, Colors = "#000000,#111111,#222222",
    };

    private static Fish Glimmer => new()
    {
        Id = 51, Name = "Test Glimmer", Rarity = Rarity.Rare, Chance = 10, MinGrams = 100, MaxGrams = 900, Price = 3, Currency = Seasonal, Difficulty = 6, Colors = "#000000,#111111,#222222",
    };

    [Fact]
    public async Task NextToDeepWaterThePlayerCanFishAndAwayFromItNot()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");

        await test.StepAsync(ann, Shore);
        Assert.True(ann.Messages.OfType<SpotMessage>().Last().Near);

        await test.StepAsync(ann, Field);
        Assert.False(ann.Messages.OfType<SpotMessage>().Last().Near);
    }

    [Fact]
    public async Task OnlyTheWaterFurniOfTheSettingCount()
    {
        await using var test = await LakeTest.StartAsync(water: "bw_water_1");
        var ann = await test.ArriveAsync("Ann");

        await test.StepAsync(ann, Shore);
        Assert.False(ann.Messages.OfType<SpotMessage>().Last().Near);

        await test.Hotel.ChangeSettingAsync("water_furni", "bw_water_2,bw_water_1");
        await test.StepAsync(ann, Field);
        await test.StepAsync(ann, Shore);
        Assert.True(ann.Messages.OfType<SpotMessage>().Last().Near);
    }

    [Fact]
    public async Task ACastShowsTheRodAndWalkingAwayGivesTheOldEffectBack()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann", effect: 7);
        await test.StepAsync(ann, Shore);

        Assert.True((await test.CastAsync(ann)).Ok);
        Assert.Equal(Rod, test.EffectOf(ann));
        Assert.True(ann.Messages.OfType<SpotMessage>().Last().RodOut);

        await test.StepAsync(ann, Field);
        Assert.Equal(7, test.EffectOf(ann));
        Assert.False(ann.Messages.OfType<SpotMessage>().Last().RodOut);
    }

    [Theory]
    [InlineData(3, 4, 4, 4)]
    [InlineData(6, 5, 5, 5)]
    [InlineData(3, 3, 4, 4)]
    [InlineData(5, 6, 5, 5)]
    public async Task ACastNamesTheWaterTileNextToTheAvatar(int x, int y, int waterX, int waterY)
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, new Tile(x, y));

        var cast = await test.CastAsync(ann);

        Assert.True(cast.Ok, cast.Error);
        Assert.Equal((waterX, waterY), (cast.WaterX, cast.WaterY));
    }

    [Fact]
    public async Task ACastFarFromWaterIsRefused()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann", effect: 7);
        await test.StepAsync(ann, Field);

        var cast = await test.CastAsync(ann);

        Assert.Equal((false, "not_near_water"), (cast.Ok, cast.Error));
        Assert.Equal(7, test.EffectOf(ann));
    }

    [Fact]
    public async Task ACastNeedsAFishThatLivesInThisWater()
    {
        await using var test = await LakeTest.StartAsync(fish: [new Fish { Id = 52, Name = "Canal Fish", Chance = 1, MinGrams = 1, MaxGrams = 2, Waters = "val13_water" }]);
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);

        Assert.Equal("no_fish", (await test.CastAsync(ann)).Error);
    }

    [Fact]
    public async Task AStrikeBeforeTheBiteScaresTheFishAway()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        var cast = await test.CastAsync(ann);

        var strike = await test.Hotel.RequestFromClientAsync(ann, new StrikeRequest(cast.Cast));

        Assert.Equal((false, "too_early"), (strike.Ok, strike.Error));
        Assert.Equal("no_fight", (await test.Hotel.RequestFromClientAsync(ann, new LandRequest(cast.Cast, true))).Error);
        Assert.Empty((await test.BucketAsync(ann)).Rows);
    }

    [Fact]
    public async Task AStrikeAfterTheStrikeTimeIsTooLate()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        var cast = await test.CastAsync(ann);

        await test.Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(cast.BiteInMs + cast.StrikeMs + 600));

        Assert.Contains((await test.Hotel.RequestFromClientAsync(ann, new StrikeRequest(cast.Cast))).Error, new[] { "too_late", "no_cast" });
    }

    [Fact]
    public async Task AFightThatLastsTheFillTimeLandsTheFish()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);

        var (fight, land) = await test.FishAsync(ann);

        Assert.Equal(Perch.Id, land.Catch.FishId);
        Assert.Equal(300, land.Catch.Grams);
        Assert.True(land.Catch.NewSpecies);
        Assert.Equal(Rarity.Common, fight.Rarity);
        Assert.Equal([new BucketRow(Perch.Id, 1, 300, 1)], (await test.BucketAsync(ann)).Rows);
        Assert.Equal([new BucketRow(Perch.Id, 1, 300, 1)], ann.Messages.OfType<BucketMessage>().Last().Rows);
    }

    [Fact]
    public void AHarderFishNeedsMoreTimeInTheZoneAndLeavesASmallerZone()
    {
        var easy = Anglers.FightFor(Perch, 1, 1);
        var hard = Anglers.FightFor(Glimmer, 1, 1);

        Assert.True(hard.FillMs > easy.FillMs);
        Assert.True(hard.EscapeMs < easy.EscapeMs);
        Assert.True(hard.Zone < easy.Zone);
        Assert.All([easy, hard], fight => Assert.InRange(fight.Zone, 0.1, 0.5));
    }

    [Fact]
    public void TheFightShowsThePictureOfTheFishUnderWater()
    {
        var salmon = Perch;
        salmon.Image = "petfood9";

        Assert.Equal("petfood9", Anglers.FightFor(salmon, 1, 1).Image);
    }

    [Fact]
    public void EachExampleFishHasItsOwnHabboPicture()
    {
        Assert.All(ExampleFish.All, fish => Assert.Matches(@"^([a-z0-9_*]+|fish/[a-z-]+\.png)$", fish.Image));
        Assert.Contains(ExampleFish.All, fish => fish.Image == "fish/sea-turtle.png");
        Assert.Equal(ExampleFish.All.Count, ExampleFish.All.Select(fish => fish.Image).Distinct().Count());
    }

    [Fact]
    public async Task ALandingSoonerThanTheFillTimeIsRefused()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        var cast = await test.CastAsync(ann);
        await test.Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(cast.BiteInMs));
        var strike = await test.Hotel.RequestFromClientAsync(ann, new StrikeRequest(cast.Cast));

        await test.Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(strike.Fight.FillMs / 2));
        var land = await test.Hotel.RequestFromClientAsync(ann, new LandRequest(cast.Cast, true));

        Assert.Equal((false, "too_fast"), (land.Ok, land.Error));
        Assert.Empty((await test.BucketAsync(ann)).Rows);
    }

    [Fact]
    public async Task AFishThatGetsAwayIsNotKeptAndTheRoomSeesIt()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        var bob = await test.ArriveAsync("Bob");
        await test.StepAsync(ann, Shore);

        var (_, land) = await test.FishAsync(ann, caught: false);

        Assert.True(land.Ok);
        Assert.Equal(0, land.Catch.FishId);
        Assert.Empty((await test.BucketAsync(ann)).Rows);
        Assert.Equal([AnglerPhase.Waiting, AnglerPhase.Fighting, AnglerPhase.Escaped], bob.Messages.OfType<AnglerMessage>().Where(message => message.Player == ann.Id).Select(message => message.Phase));
    }

    [Fact]
    public async Task TheRoomSeesTheLandedFish()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        var bob = await test.ArriveAsync("Bob");
        await test.StepAsync(ann, Shore);

        await test.FishAsync(ann);

        Assert.Equal(new AnglerMessage(ann.Id, AnglerPhase.Caught, Perch.Id, 300), bob.Messages.OfType<AnglerMessage>().Last());
    }

    [Fact]
    public async Task APlayerWhoComesInSeesTheAnglersOfTheRoom()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        await test.CastAsync(ann);

        var bob = await test.ArriveAsync("Bob");

        Assert.Equal(new AnglerMessage(ann.Id, AnglerPhase.Waiting, 0, 0), bob.Messages.OfType<AnglerMessage>().Last());
    }

    [Fact]
    public async Task TheSameFishAgainIsNotNewAndNotARecord()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);

        await test.FishAsync(ann);
        var (_, second) = await test.FishAsync(ann);

        Assert.Equal((false, false), (second.Catch.NewSpecies, second.Catch.Record));
        Assert.Equal([new BucketRow(Perch.Id, 2, 300, 2)], (await test.BucketAsync(ann)).Rows);
    }

    [Fact]
    public async Task ReelingInEndsTheCast()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        var cast = await test.CastAsync(ann);

        await test.Hotel.SendFromClientAsync(ann, new ReelMessage());
        await test.Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(cast.BiteInMs));

        Assert.Equal("no_cast", (await test.Hotel.RequestFromClientAsync(ann, new StrikeRequest(cast.Cast))).Error);
        Assert.True((await test.CastAsync(ann)).Ok);
    }

    [Fact]
    public async Task LeavingTheRoomEndsTheCast()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        var cast = await test.CastAsync(ann);

        await test.Hotel.LeaveRoomAsync(ann);
        await test.Hotel.AdvanceAsync(TimeSpan.FromMilliseconds(cast.BiteInMs));

        Assert.Equal("no_cast", (await test.Hotel.RequestFromClientAsync(ann, new StrikeRequest(cast.Cast))).Error);
    }

    [Fact]
    public async Task SellingAKindPaysItsPriceForEachFish()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.StepAsync(ann, Shore);
        await test.FishAsync(ann);
        await test.FishAsync(ann);

        var sale = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(Perch.Id));

        Assert.Equal((true, "", 2), (sale.Ok, sale.Error, sale.Sold));
        Assert.Equal([new Price(-1, 14)], sale.Paid);
        Assert.Equal(14, ann.Wallet.GetValueOrDefault(Currency.Credits));
        Assert.Equal([new BucketRow(Perch.Id, 0, 300, 2)], (await test.BucketAsync(ann)).Rows);
        Assert.Equal("nothing_to_sell", (await test.Hotel.RequestFromClientAsync(ann, new SellRequest(Perch.Id))).Error);
        Assert.Equal(14, ann.Wallet.GetValueOrDefault(Currency.Credits));
    }

    [Fact]
    public async Task SellingEverythingPaysEachCurrencyAlsoASeasonalOne()
    {
        await using var test = await LakeTest.StartAsync(fish: [Perch, Glimmer]);
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 2);
        await test.GiveAsync(ann, Glimmer, 5);

        var sale = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.Equal(7, sale.Sold);
        Assert.Equal([new Price(-1, 14), new Price(Seasonal, 15)], sale.Paid);
        Assert.Equal(14, ann.Wallet.GetValueOrDefault(Currency.Credits));
        Assert.Equal(15, ann.Wallet.GetValueOrDefault(new Currency(Seasonal)));
    }

    [Fact]
    public async Task AFishWithoutAPriceStaysInTheBucket()
    {
        var free = Perch;
        free.Price = 0;
        await using var test = await LakeTest.StartAsync(fish: [free]);
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 2);

        Assert.Equal("nothing_to_sell", (await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0))).Error);
        Assert.Equal(2, (await test.BucketAsync(ann)).Rows.Single().Count);
    }

    [Fact]
    public async Task ASaleThatACrashStoppedIsPaidOnce()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        // The crash came after the payment and before the bucket was stored.
        await test.Hotel.Storage.Table<Catch>().UpsertAsync(new Catch { PlayerId = ann.Id, FishId = Perch.Id, Count = 3, Caught = 3, BestGrams = 300, Selling = 3 });
        await test.PlayersOf().Actions.GiveCurrencyAsync(ann.Id, Currency.Credits, 21, OnceKey.Forever($"fishing:sale:{ann.Id}:{Perch.Id}:{default(DateTime).Ticks}:0"));

        await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.Equal(21, ann.Wallet.GetValueOrDefault(Currency.Credits));
        var row = await test.Hotel.Storage.Table<Catch>().GetAsync(ann.Id, Perch.Id);
        Assert.Equal((0, 3L, 0), (row!.Count, row.Sold, row.Selling));
    }

    [Fact]
    public async Task APaymentWithoutAnAnswerIsFinishedLaterAndNeverPaidTwice()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 3);
        // The hotel pays, but its answer does not come back.
        var lost = test.BucketWith(Flaky.PaysThenFails(test.PlayersOf(), CallError.Unavailable));

        var first = await lost.SellAsync(ann, 0);
        var open = await test.Hotel.Storage.Table<Catch>().GetAsync(ann.Id, Perch.Id);
        open!.Count++;
        await test.Hotel.Storage.Table<Catch>().UpsertAsync(open);
        var second = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.False(first.Ok);
        Assert.True(second.Ok, second.Error);
        Assert.Equal(28, ann.Wallet.GetValueOrDefault(Currency.Credits));
        var row = await test.Hotel.Storage.Table<Catch>().GetAsync(ann.Id, Perch.Id);
        Assert.Equal((0, 4L, 0), (row!.Count, row.Sold, row.Selling));
    }

    [Fact]
    public async Task ASaleTheHotelRefusesKeepsTheFish()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 3);
        var refused = test.BucketWith(Flaky.Refuses(test.PlayersOf()));

        var answer = await refused.SellAsync(ann, 0);

        Assert.Equal("sale_failed", answer.Error);
        var row = await test.Hotel.Storage.Table<Catch>().GetAsync(ann.Id, Perch.Id);
        Assert.Equal((3, 0L), (row!.Count, row.Sold));
        Assert.Equal(0, ann.Wallet.GetValueOrDefault(Currency.Credits));
    }

    [Fact]
    public async Task FinishingAStoppedSaleShowsItAndUpdatesTheBucket()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.Hotel.Storage.Table<Catch>().UpsertAsync(new Catch { PlayerId = ann.Id, FishId = Perch.Id, Count = 3, Caught = 3, BestGrams = 300, Selling = 3 });
        ann.Messages.Clear();

        var answer = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.True(answer.Ok, answer.Error);
        Assert.Equal(3, answer.Sold);
        Assert.Equal(0, ann.Messages.OfType<BucketMessage>().Last().Rows.Single().Count);
    }

    [Fact]
    public async Task AnAnglerWhoLeavesIsGoneForTheOthers()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        var bob = await test.ArriveAsync("Bob");
        await test.StepAsync(ann, Shore);
        await test.CastAsync(ann);

        await test.Hotel.LeaveRoomAsync(ann);

        Assert.Equal(new AnglerMessage(ann.Id, AnglerPhase.None, 0, 0), bob.Messages.OfType<AnglerMessage>().Last());
    }

    [Fact]
    public async Task AListOfManyFishStillFitsInOneMessage()
    {
        var many = Enumerable.Range(1, FishCatalog.MostFish).Select(id => new Fish
        {
            Id = id, Name = new string('n', 48), Rarity = Rarity.Common, Chance = 1, MinGrams = 1, MaxGrams = 1, Price = 1, Currency = -1, Difficulty = 1,
            Colors = "#000000,#111111,#222222", Image = $"https://hotel.example/{new string('i', 200)}/{id}.png",
        }).ToList();
        await using var test = await LakeTest.StartAsync(fish: many);

        var ann = await test.ArriveAsync("Ann");

        var list = Assert.Single(ann.Messages.OfType<FishList>());
        Assert.InRange(list.Fish.Count, 1, FishCatalog.MostFish - 1);
        Assert.Contains(test.Hotel.Log, line => line.Message.Contains("fit"));
    }

    [Fact]
    public async Task AListOfManySmallFishStillFitsInOneMessage()
    {
        var many = Enumerable.Range(1, 400).Select(id => new Fish
        {
            Id = id, Name = $"Fish {id}", Rarity = Rarity.Legendary, Shape = FishShape.Round, Pattern = FishPattern.Stripes, Chance = 1, MinGrams = 100, MaxGrams = 2000,
            Price = 5, Currency = -1, Difficulty = 5, Colors = "#000000,#111111,#222222", Image = "coralking_c18_tropicalfish",
        }).ToList();
        await using var test = await LakeTest.StartAsync(fish: many);

        var ann = await test.ArriveAsync("Ann");

        Assert.Single(ann.Messages.OfType<FishList>());
    }

    [Fact]
    public async Task APaymentThatWasNotMadeIsMadeByTheNextSale()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 3);
        var down = test.BucketWith(Flaky.Fails(test.PlayersOf(), CallError.Failed));

        var first = await down.SellAsync(ann, 0);
        var second = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.False(first.Ok);
        Assert.True(second.Ok, second.Error);
        Assert.Equal(21, ann.Wallet.GetValueOrDefault(Currency.Credits));
        Assert.Equal(3, second.Sold);
    }

    [Fact]
    public async Task ARefusedTryAfterALostAnswerNeverTakesFishWithoutPay()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 3);
        await test.BucketWith(Flaky.PaysThenFails(test.PlayersOf(), CallError.Unavailable)).SellAsync(ann, 0);
        await test.BucketWith(Flaky.Refuses(test.PlayersOf())).SellAsync(ann, 0);
        var open = await test.Hotel.Storage.Table<Catch>().GetAsync(ann.Id, Perch.Id);
        open!.Count += 2;
        await test.Hotel.Storage.Table<Catch>().UpsertAsync(open);

        var answer = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.True(answer.Ok, answer.Error);
        Assert.Equal(35, ann.Wallet.GetValueOrDefault(Currency.Credits));
    }

    [Fact]
    public async Task ABucketThatStartsAgainIsPaidAgain()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");
        await test.GiveAsync(ann, Perch, 3);
        await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));
        // The owner emptied the table of catches, and the player caught the fish again.
        await test.Hotel.Storage.Table<Catch>().UpsertAsync(new Catch { PlayerId = ann.Id, FishId = Perch.Id, Count = 3, Caught = 3, BestGrams = 300, FirstCaughtAt = new DateTime(2027, 1, 1) });

        var answer = await test.Hotel.RequestFromClientAsync(ann, new SellRequest(0));

        Assert.True(answer.Ok, answer.Error);
        Assert.Equal(42, ann.Wallet.GetValueOrDefault(Currency.Credits));
    }

    [Fact]
    public async Task StoppingThePluginGivesTheOldEffectBack()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann", effect: 7);
        await test.StepAsync(ann, Shore);
        await test.CastAsync(ann);

        await test.Hotel.StopAsync();

        Assert.Equal(7, test.EffectOf(ann));
    }

    [Fact]
    public async Task ANewHotelGetsTheExampleFish()
    {
        await using var hotel = await FakeHotel.StartAsync<FishingPlugin>();
        var ann = await hotel.LoginAsync("Ann");

        await hotel.ClientReadyAsync(ann);

        Assert.Equal(ExampleFish.All.Count, ann.Messages.OfType<FishList>().Single().Fish.Count);
        Assert.Contains(ann.Messages.OfType<FishList>().Single().Fish, fish => fish.Rarity == Rarity.Legendary);
    }

    [Fact]
    public async Task AChangedFishListReachesThePlayers()
    {
        await using var test = await LakeTest.StartAsync();
        var ann = await test.ArriveAsync("Ann");

        await test.Hotel.Storage.Table<Fish>().UpsertAsync(Glimmer);
        await test.Hotel.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Equal([Perch.Id, Glimmer.Id], ann.Messages.OfType<FishList>().Last().Fish.Select(fish => fish.Id));
    }

    /// <summary>A lake room with one deep water patch of 2 by 2 tiles at 4,4.</summary>
    private sealed class LakeTest(FakeHotel hotel, FakeRoom room) : IAsyncDisposable
    {
        private int _avatars;

        public FakeHotel Hotel => hotel;

        public static async Task<LakeTest> StartAsync(string water = "bw_water_2", IReadOnlyList<Fish>? fish = null)
        {
            var hotel = await FakeHotel.StartAsync<FishingPlugin>(options =>
            {
                options.Settings["example_fish"] = "false";
                options.Settings["shortest_wait_seconds"] = "5";
                options.Settings["longest_wait_seconds"] = "5";
            });

            foreach (var one in fish ?? [Perch]) {
                await hotel.Storage.Table<Fish>().UpsertAsync(one);
            }

            await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
            var room = hotel.Rooms.AddRoom(Lake, 12, 12);
            room.Furni.Add(new FurniInfo(new FurniId(1), 25362, water, "water", new Tile(4, 4), 2, 2, 0, 0, "0", Lake.OwnerId));

            return new LakeTest(hotel, room);
        }

        public async Task<FakePlayer> ArriveAsync(string name, int effect = 0)
        {
            var player = await hotel.LoginAsync(name);
            await hotel.ClientReadyAsync(player);
            await hotel.EnterRoomAsync(player, Lake);
            room.Avatars.Add(new AvatarInfo(new AvatarId(++_avatars), player.Id, name, Field, 0, 2, GameTeam.None, effect, 0, false));
            player.Tile = Field;

            return player;
        }

        public async Task StepAsync(FakePlayer player, Tile to)
        {
            var index = room.Avatars.FindIndex(avatar => avatar.PlayerId == player.Id);
            var avatar = room.Avatars[index];
            room.Avatars[index] = avatar with { Tile = to };
            player.Tile = to;
            await hotel.PublishAsync(new PlayerStepped(player, Lake.Id, avatar.Id, avatar.Tile, to));
        }

        public int EffectOf(FakePlayer player) => room.Avatars.Single(avatar => avatar.PlayerId == player.Id).Effect;

        public Task<CastAnswer> CastAsync(FakePlayer player) => hotel.RequestFromClientAsync(player, new CastRequest());

        /// <summary>Casts, strikes at the bite and lands after the fill time.</summary>
        public async Task<(FightView Fight, LandAnswer Land)> FishAsync(FakePlayer player, bool caught = true)
        {
            var cast = await CastAsync(player);
            Assert.True(cast.Ok, cast.Error);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(cast.BiteInMs));
            var strike = await hotel.RequestFromClientAsync(player, new StrikeRequest(cast.Cast));
            Assert.True(strike.Ok, strike.Error);
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(strike.Fight.FillMs));

            return (strike.Fight, await hotel.RequestFromClientAsync(player, new LandRequest(cast.Cast, caught)));
        }

        public async Task<BucketMessage> BucketAsync(FakePlayer player)
        {
            var rows = await hotel.Storage.Table<Catch>().WhereAsync(row => row.PlayerId, player.Id, 100);

            return new BucketMessage(rows.Select(row => new BucketRow(row.FishId, row.Count, row.BestGrams, row.Caught)).ToList());
        }

        public Task GiveAsync(FakePlayer player, Fish fish, int count) =>
            hotel.Storage.Table<Catch>().UpsertAsync(new Catch { PlayerId = player.Id, FishId = fish.Id, Count = count, Caught = count, BestGrams = fish.MinGrams }).AsTask();

        public IPlayers PlayersOf() => (IPlayers)hotel.Services.GetService(typeof(IPlayers))!;

        public Bucket BucketWith(IPlayers players) => new(Get<IStorage>(), Get<FishCatalog>(), players, Get<IClientMessages>(), Get<TimeProvider>(), Get<IPluginLog>());

        private T Get<T>() => (T)hotel.Services.GetService(typeof(T))!;

        public ValueTask DisposeAsync() => hotel.DisposeAsync();
    }
}

/// <summary>The players of the hotel, but a payment goes wrong: it is refused, or it is made and its answer is lost.</summary>
public class Flaky : DispatchProxy
{
    private object _inner = null!;
    private Func<MethodInfo, object?[]?, object?>? _currency;

    public static IPlayers PaysThenFails(IPlayers players, CallError error) => Wrap(players, (inner, method, args) =>
    {
        ((ValueTask<GrantResult>)method.Invoke(inner, args)!).AsTask().GetAwaiter().GetResult();

        return ValueTask.FromException<GrantResult>(new PluginCallException(error, "No answer."));
    });

    public static IPlayers Fails(IPlayers players, CallError error) =>
        Wrap(players, (_, _, _) => ValueTask.FromException<GrantResult>(new PluginCallException(error, "No answer.")));

    public static IPlayers Refuses(IPlayers players) =>
        Wrap(players, (_, _, _) => ValueTask.FromException<GrantResult>(new PluginCallException(CallError.Invalid, "Refused.")));

    private static IPlayers Wrap(IPlayers players, Func<object, MethodInfo, object?[]?, object?> give)
    {
        var actions = Create<IPlayerActions, Flaky>();
        ((Flaky)(object)actions)._inner = players.Actions;
        ((Flaky)(object)actions)._currency = (method, args) => give(players.Actions, method, args);
        var outer = Create<IPlayers, Flaky>();
        ((Flaky)(object)outer)._inner = players;
        ((Flaky)(object)outer)._currency = (method, args) => method.Name == "get_Actions" ? actions : method.Invoke(players, args);

        return outer;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method!.Name is "GiveCurrencyAsync" or "get_Actions" ? _currency!(method, args) : method.Invoke(_inner, args);
}
