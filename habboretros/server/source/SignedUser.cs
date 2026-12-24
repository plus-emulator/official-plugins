using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Plus.Plugin;

namespace HabboRetros;

/// <summary>The <c>user</c> value of HabboRetros: <c>v1.&lt;payload&gt;.&lt;signature&gt;</c>, valid for 10 minutes after its time.</summary>
public static class SignedUser
{
    /// <summary>What the plugin signs for a player: the id, because a new owner of an old name must not get the reward of that name.</summary>
    public static string ValueOf(PlayerId player) => player.Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A value with only digits is always a player id, also when a player has such a name.</summary>
    public static bool IsId(string user) => user != "" && user.All(char.IsAsciiDigit);

    /// <summary>A link that was signed before version 1.1.0 has the name of the player.</summary>
    public static bool Is(string user, Voter player) =>
        IsId(user) ? user == ValueOf(player.Id) : string.Equals(user, player.Name, StringComparison.OrdinalIgnoreCase);

    public static string Create(string user, string slug, string secret, DateTimeOffset now)
    {
        var payload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { u = user, h = slug, t = now.ToUnixTimeSeconds() }));
        var signed = $"v1.{payload}";
        var signature = Base64Url.EncodeToString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.ASCII.GetBytes(signed)));

        return $"{signed}.{signature}";
    }
}

public static class Streak
{
    /// <summary>A counted vote continues the streak when it comes within the grace after the last counted vote.</summary>
    public static int Next(int streak, DateTime lastVoteAt, DateTime votedAt, int graceHours) =>
        IsAlive(streak, lastVoteAt, votedAt, graceHours) ? streak + 1 : 1;

    public static bool IsAlive(int streak, DateTime lastVoteAt, DateTime now, int graceHours) =>
        streak > 0 && now - lastVoteAt <= TimeSpan.FromHours(graceHours);
}
