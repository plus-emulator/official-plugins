using Plus.Plugin;

namespace BuildBar;

/// <summary>Keeps the build profiles of each player.</summary>
public sealed class Profiles(IStorage storage, ISettings<BuildBarSettings> settings)
    : IRequestHandler<OpenRequest, BarAnswer>,
        IRequestHandler<AddRequest, BarAnswer>,
        IRequestHandler<RenameRequest, BarAnswer>,
        IRequestHandler<RemoveRequest, BarAnswer>,
        IRequestHandler<SelectRequest, BarAnswer>,
        IRequestHandler<SetSlotRequest, BarAnswer>,
        IRequestHandler<ClearSlotRequest, BarAnswer>
{
    public const int Slots = 9;
    public const int MostProfilesEver = 30;
    public const int LongestNameEver = 50;
    public const int LongestParam = 100;

    public ValueTask<BarAnswer> HandleAsync(OpenRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(AddRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(RenameRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(RemoveRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(SelectRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(SetSlotRequest request, MessageContext context) => NotYet();
    public ValueTask<BarAnswer> HandleAsync(ClearSlotRequest request, MessageContext context) => NotYet();

    private ValueTask<BarAnswer> NotYet() => throw new NotImplementedException($"{storage} {settings}");
}
