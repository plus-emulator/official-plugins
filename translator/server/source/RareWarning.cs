using Plus.Plugin;

namespace Translator;

/// <summary>A warning that goes to the log at most once a minute, because its cause can come back with every chat line.</summary>
public sealed class RareWarning(TimeProvider clock, IPluginLog log)
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(1);

    private long? _writtenAt;

    public void Write(string message)
    {
        if (_writtenAt is { } at && clock.GetElapsedTime(at) < Quiet) {
            return;
        }

        _writtenAt = clock.GetTimestamp();
        log.Warning(message);
    }
}
