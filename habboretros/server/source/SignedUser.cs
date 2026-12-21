using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HabboRetros;

/// <summary>The <c>user</c> value of HabboRetros: <c>v1.&lt;payload&gt;.&lt;signature&gt;</c>, valid for 10 minutes after its time.</summary>
public static class SignedUser
{
    public static string Create(string username, string slug, string secret, DateTimeOffset now)
    {
        var payload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { u = username, h = slug, t = now.ToUnixTimeSeconds() }));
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
