using Plus.Plugin;

namespace Translator;

public enum PauseReason
{
    TooManyCalls,
    NoQuota,
    KeyRefused,
    Failures,
}

public sealed record Pause(PauseReason Reason, DateTimeOffset Until);

/// <summary>Knows whether calls to Azure make sense now. Only code on the plugin's queue uses it.</summary>
public sealed class ServiceHealth(TimeProvider clock, IPluginLog log)
{
    private const int MostFailures = 5;
    private static readonly TimeSpan DefaultRetry = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan QuotaPause = TimeSpan.FromHours(1);
    private static readonly TimeSpan KeyPause = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FailurePause = TimeSpan.FromSeconds(30);

    private (PauseReason Reason, long From, TimeSpan Time)? _pause;
    private int _failuresInARow;
    private bool _warned;

    /// <summary>The pause that runs now, or null.</summary>
    public Pause? Pause => _pause is { } pause && Left > TimeSpan.Zero ? new Pause(pause.Reason, clock.GetUtcNow() + Left) : null;

    private TimeSpan Left => _pause is { } pause ? pause.Time - clock.GetElapsedTime(pause.From) : TimeSpan.Zero;

    public void Record(TranslateReply reply)
    {
        switch (reply.Result) {
            case CallResult.Done:
                _failuresInARow = 0;
                _warned = false;
                break;
            case CallResult.TooManyCalls:
                PauseFor(reply.RetryAfter ?? DefaultRetry, PauseReason.TooManyCalls);
                break;
            case CallResult.NoQuota:
                PauseFor(QuotaPause, PauseReason.NoQuota);
                break;
            case CallResult.KeyRefused:
                PauseFor(KeyPause, PauseReason.KeyRefused);

                if (!_warned) {
                    _warned = true;
                    log.Warning("Azure did not accept the key. Check the settings azure_key, azure_region and azure_endpoint. Nothing new is translated until the key works.");
                }

                break;
            case CallResult.Failed when ++_failuresInARow >= MostFailures:
                _failuresInARow = 0;
                PauseFor(FailurePause, PauseReason.Failures);
                break;
        }
    }

    /// <summary>Starts again without a pause, because the owner changed the key, the region or the endpoint.</summary>
    public void Reset()
    {
        _pause = null;
        _failuresInARow = 0;
        _warned = false;
    }

    /// <summary>Calls run at the same time, so a short pause must not end a longer one.</summary>
    private void PauseFor(TimeSpan time, PauseReason reason)
    {
        if (time > Left) {
            _pause = (reason, clock.GetTimestamp(), time);
        }
    }
}
