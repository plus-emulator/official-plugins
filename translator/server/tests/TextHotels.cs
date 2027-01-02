using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Plus.Plugin;
using Plus.Plugin.Testing;
using Xunit;

namespace Translator.Tests;

/// <summary>The JSON of the files of a hotel.</summary>
internal static class HotelJson
{
    public static string Flat(params string[] texts) =>
        JsonSerializer.Serialize(texts.Select((text, index) => (text, index)).ToDictionary(entry => $"key.{entry.index}", entry => entry.text));
}

internal static class TextHotels
{
    /// <summary>The hash as the client part writes it, so a test does not lean on the code that it tests.</summary>
    public static string HashOf(string text)
    {
        var hash = 0xcbf29ce484222325UL;

        foreach (var unit in text) {
            hash = unchecked((hash ^ (byte)unit) * 0x100000001b3UL);
            hash = unchecked((hash ^ (byte)(unit >> 8)) * 0x100000001b3UL);
        }

        return hash.ToString("x16");
    }

    /// <summary>A hotel that translates chat and hotel texts and has read these files.</summary>
    public static Task<FakeHotel> StartAsync(FakeAzure azure, string textFiles, params (string Name, string Value)[] settings) =>
        StartAsync<TranslatorPlugin>(azure, textFiles, settings);

    public static async Task<FakeHotel> StartAsync<TPlugin>(FakeAzure azure, string textFiles, params (string Name, string Value)[] settings) where TPlugin : TranslatorPlugin, new()
    {
        var all = new[] { ("mode", "Both"), ("text_files", textFiles) }.Concat(settings)
            .GroupBy(setting => setting.Item1)
            .Select(same => same.Last())
            .ToArray();
        var hotel = typeof(TPlugin) == typeof(TranslatorPlugin)
            ? await Hotels.StartAsync(azure, all)
            : await Hotels.StartAsync<TPlugin>(azure, all);
        await hotel.SettleTextsAsync();

        return hotel;
    }

    /// <summary>Waits for work beside the plugin's queue and runs the queue meanwhile, because that work can wait for the queue.</summary>
    /// <param name="work">Gives the task of the work that runs now, which can be another one after the queue ran.</param>
    public static async Task WaitWithQueueAsync(this FakeHotel hotel, Func<Task> work)
    {
        var clock = Stopwatch.StartNew();

        while (!work().IsCompleted) {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "The work beside the plugin's queue did not end.");
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await Task.Delay(1);
        }

        await work();
    }

    /// <summary>Lets waiting texts go out and waits for the downloads and calls beside the plugin's queue.</summary>
    public static async Task SettleTextsAsync(this FakeHotel hotel)
    {
        var texts = hotel.Services.GetRequiredService<HotelTexts>();

        for (var pass = 0; pass < 4; pass++) {
            await hotel.WaitWithQueueAsync(texts.IdleAsync);
            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }

        await hotel.WaitWithQueueAsync(texts.IdleAsync);
        await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
    }

    /// <summary>Lets waiting texts go out, without waiting for the answer of Azure.</summary>
    public static async Task FlushTextsAsync(this FakeHotel hotel, FakeAzure azure, int calls)
    {
        await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        await azure.WaitForTranslateCallsAsync(calls);
    }

    /// <summary>Lets fake time pass in steps of a minute, so that work which a job starts can finish between them.</summary>
    public static async Task PassMinutesAsync(this FakeHotel hotel, int minutes)
    {
        for (var minute = 0; minute < minutes; minute++) {
            await hotel.AdvanceAsync(TimeSpan.FromMinutes(1));
            await hotel.SettleTextsAsync();
        }
    }

    public static Task AskHashesAsync(this FakeHotel hotel, FakePlayer player, params string[] hashes) =>
        hotel.SendFromClientAsync(player, new TextsAskMessage(hashes));

    public static Task AskAsync(this FakeHotel hotel, FakePlayer player, params string[] texts) =>
        hotel.AskHashesAsync(player, texts.Select(HashOf).ToArray());

    /// <summary>Asks for these texts and returns the answer for each, with null for a text that got none.</summary>
    public static async Task<List<string?>> TranslateTextsAsync(this FakeHotel hotel, FakePlayer player, params string[] texts)
    {
        var before = player.TextAnswers().Count;
        await hotel.AskAsync(player, texts);
        await hotel.SettleTextsAsync();
        var answers = player.TextAnswers().Skip(before).ToList();

        return texts.Select(text => answers.LastOrDefault(answer => answer.Hash == HashOf(text))?.Text).ToList();
    }

    public static List<TextAnswer> TextAnswers(this FakePlayer player) => player.Messages.OfType<TextsMessage>().SelectMany(message => message.Texts).ToList();

    /// <summary>The calls to Azure for hotel texts, which are the ones with tags.</summary>
    public static List<AzureCall> TextCalls(this FakeAzure azure) => azure.TranslateCalls.Where(call => call.IsHtml).ToList();

    public static List<string> SentTexts(this FakeAzure azure) => azure.TextCalls().SelectMany(call => call.Texts).ToList();

    public static long Characters(IEnumerable<string> texts) => texts.Sum(text => (long)text.Length);

    /// <summary>The key of a saved translation: the hotel language, the language of the translation and the hash of the text.</summary>
    public static string RowIdOf(string language, string text, string from = "en") => $"{from}>{language}:{HashOf(text)}";

    public static async Task<string?> SavedAsync(this FakeHotel hotel, string language, string text, string from = "en") =>
        (await hotel.Storage.Table<TextRow>().GetAsync(RowIdOf(language, text, from)))?.Text;

    public static async Task SaveAsync(this FakeHotel hotel, string language, string text, string translation) =>
        await hotel.Storage.Table<TextRow>().UpsertAsync(new TextRow { Id = RowIdOf(language, text), Text = translation });

    /// <summary>
    /// Like <see cref="SettleTextsAsync"/>, for a test that makes work beside the plugin's queue end with an
    /// <see cref="InvalidOperationException"/>.
    /// </summary>
    public static async Task SettleThroughErrorsAsync(this FakeHotel hotel)
    {
        var texts = hotel.Services.GetRequiredService<HotelTexts>();

        for (var pass = 0; pass < 4; pass++) {
            try {
                await hotel.WaitWithQueueAsync(texts.IdleAsync);
            }
            catch (InvalidOperationException) {
                // The error that the test made.
            }

            await hotel.PublishAsync(new RoomLoaded(Hotels.Garden));
            await hotel.AdvanceAsync(TimeSpan.FromMilliseconds(250));
        }
    }

    public static IEnumerable<string> Warnings(this FakeHotel hotel) =>
        hotel.Log.Where(line => line.Level == PluginLogLevel.Warning).Select(line => line.Message);

    /// <summary>A text of one letter, repeated, so that each text of a test has its own length and first letter.</summary>
    public static string Letters(char letter, int length) => new(letter, length);

    /// <summary>Different texts of one length.</summary>
    public static string[] Numbered(int count, int length) =>
        Enumerable.Range(0, count).Select(number => $"Text {number:D4} ".PadRight(length, 'x')).ToArray();
}
