using Plus.Plugin;

namespace BuildTool;

public sealed class Builders
{
    public ValueTask<BuildResult> SelectAsync(IPlayer player, FurniId furni) => throw new NotImplementedException();

    public ValueTask<BuildResult> GrowAsync(IPlayer player, Grow how) => throw new NotImplementedException();

    public ValueTask<BuildResult> ClearAsync(IPlayer player) => throw new NotImplementedException();

    public ValueTask<BuildResult> MoveAsync(IPlayer player, Direction direction) => throw new NotImplementedException();

    public ValueTask<BuildResult> SetHeightAsync(IPlayer player, double height) => throw new NotImplementedException();

    public ValueTask<BuildResult> RaiseAsync(IPlayer player, double by) => throw new NotImplementedException();

    public ValueTask<BuildResult> SetStateAsync(IPlayer player, int state) => throw new NotImplementedException();

    public ValueTask<BuildResult> RotateAsync(IPlayer player, int rotation) => throw new NotImplementedException();

    public ValueTask<BuildResult> CopyAsync(IPlayer player, Direction direction) => throw new NotImplementedException();

    public ValueTask<BuildResult> PickUpAsync(IPlayer player) => throw new NotImplementedException();

    public ValueTask<BuildResult> UndoAsync(IPlayer player) => throw new NotImplementedException();

    public ValueTask<BuildResult> RedoAsync(IPlayer player) => throw new NotImplementedException();

    public ValueTask SendSelectionAsync(IPlayer player) => ValueTask.CompletedTask;

    public void Forget(PlayerId player)
    {
    }
}
