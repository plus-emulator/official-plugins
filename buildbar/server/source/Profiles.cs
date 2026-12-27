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
    private const int HighestState = 999;

    private int MostProfiles => Math.Clamp(settings.Value.MostProfiles, 1, MostProfilesEver);

    private int LongestName => Math.Clamp(settings.Value.LongestName, 1, LongestNameEver);

    public async ValueTask<BarAnswer> HandleAsync(OpenRequest request, MessageContext context)
    {
        if ((await ProfilesOf(context.Player.Id)).Count == 0) {
            var name = (request.FirstName ?? "").Trim();
            name = name.Length == 0 ? "1" : name[..Math.Min(name.Length, LongestName)];
            await storage.Table<ProfileRow>().UpsertAsync(new ProfileRow { PlayerId = context.Player.Id, ProfileId = 1, Name = name });
        }

        return await AnswerAsync(context.Player);
    }

    public async ValueTask<BarAnswer> HandleAsync(AddRequest request, MessageContext context)
    {
        var player = context.Player;
        var profiles = await ProfilesOf(player.Id);
        var name = (request.Name ?? "").Trim();

        if (NameError(name, profiles, 0) is { } error) {
            return await AnswerAsync(player, error);
        }

        if (profiles.Count >= MostProfiles) {
            return await AnswerAsync(player, "too_many");
        }

        var id = profiles.Select(profile => profile.ProfileId).DefaultIfEmpty().Max() + 1;
        await storage.Table<ProfileRow>().UpsertAsync(new ProfileRow { PlayerId = player.Id, ProfileId = id, Name = name });
        player.Data<ActiveProfile>().ProfileId = id;

        return await AnswerAsync(player);
    }

    public async ValueTask<BarAnswer> HandleAsync(RenameRequest request, MessageContext context)
    {
        var profiles = await ProfilesOf(context.Player.Id);
        var name = (request.Name ?? "").Trim();

        if (profiles.FirstOrDefault(profile => profile.ProfileId == request.ProfileId) is not { } profile) {
            return await AnswerAsync(context.Player, "not_found");
        }

        if (NameError(name, profiles, profile.ProfileId) is { } error) {
            return await AnswerAsync(context.Player, error);
        }

        profile.Name = name;
        await storage.Table<ProfileRow>().UpsertAsync(profile);

        return await AnswerAsync(context.Player);
    }

    public async ValueTask<BarAnswer> HandleAsync(RemoveRequest request, MessageContext context)
    {
        var player = context.Player.Id;
        var profiles = await ProfilesOf(player);

        if (profiles.All(profile => profile.ProfileId != request.ProfileId)) {
            return await AnswerAsync(context.Player, "not_found");
        }

        if (profiles.Count == 1) {
            return await AnswerAsync(context.Player, "last_profile");
        }

        var slots = await SlotsOf(player);

        await storage.TransactionAsync(async tables =>
        {
            await tables.Table<ProfileRow>().DeleteAsync(player, request.ProfileId);

            foreach (var slot in slots.Where(slot => slot.ProfileId == request.ProfileId)) {
                await tables.Table<SlotRow>().DeleteAsync(player, slot.ProfileId, slot.Slot);
            }
        });

        return await AnswerAsync(context.Player);
    }

    public async ValueTask<BarAnswer> HandleAsync(SelectRequest request, MessageContext context)
    {
        if (!await HasAsync(context.Player.Id, request.ProfileId)) {
            return await AnswerAsync(context.Player, "not_found");
        }

        context.Player.Data<ActiveProfile>().ProfileId = request.ProfileId;

        return await AnswerAsync(context.Player);
    }

    public async ValueTask<BarAnswer> HandleAsync(SetSlotRequest request, MessageContext context)
    {
        if (!await HasAsync(context.Player.Id, request.ProfileId)) {
            return await AnswerAsync(context.Player, "not_found");
        }

        if (request.Furni is not { Slot: >= 0 and < Slots, OfferId: > 0, TypeId: > 0, Direction: >= -1 and <= 7, State: >= 0 and <= HighestState } furni
            || (furni.Param ?? "").Length > LongestParam) {
            return await AnswerAsync(context.Player, "bad_value");
        }

        await storage.Table<SlotRow>().UpsertAsync(new SlotRow
        {
            PlayerId = context.Player.Id,
            ProfileId = request.ProfileId,
            Slot = furni.Slot,
            OfferId = furni.OfferId,
            TypeId = furni.TypeId,
            Wall = furni.Wall,
            Param = furni.Param ?? "",
            Direction = furni.Direction,
            State = furni.State,
        });

        return await AnswerAsync(context.Player);
    }

    public async ValueTask<BarAnswer> HandleAsync(ClearSlotRequest request, MessageContext context)
    {
        if (!await HasAsync(context.Player.Id, request.ProfileId)) {
            return await AnswerAsync(context.Player, "not_found");
        }

        await storage.Table<SlotRow>().DeleteAsync(context.Player.Id, request.ProfileId, request.Slot);

        return await AnswerAsync(context.Player);
    }

    private string? NameError(string name, IReadOnlyList<ProfileRow> profiles, int ownId)
    {
        if (name.Length == 0) {
            return "name_empty";
        }

        if (name.Length > LongestName) {
            return "name_too_long";
        }

        return profiles.Any(profile => profile.ProfileId != ownId && string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase)) ? "name_taken" : null;
    }

    private async Task<BarAnswer> AnswerAsync(IPlayer player, string error = "")
    {
        var profiles = await ProfilesOf(player.Id);
        var slots = (await SlotsOf(player.Id)).ToLookup(slot => slot.ProfileId);
        var active = player.Data<ActiveProfile>().ProfileId;

        // The shown profile can be gone, and a new player has not picked one.
        if (profiles.All(profile => profile.ProfileId != active)) {
            active = profiles.Count > 0 ? profiles[0].ProfileId : 0;
        }

        return new(error, [.. profiles.Select(profile => new ProfileView(profile.ProfileId, profile.Name, [.. slots[profile.ProfileId].OrderBy(slot => slot.Slot).Select(View)]))],
            active, MostProfiles, LongestName);
    }

    private static SlotView View(SlotRow slot) => new(slot.Slot, slot.OfferId, slot.TypeId, slot.Wall, slot.Param, slot.Direction, slot.State);

    private async Task<bool> HasAsync(PlayerId player, int profile) => await storage.Table<ProfileRow>().GetAsync(player, profile) != null;

    private async Task<IReadOnlyList<ProfileRow>> ProfilesOf(PlayerId player) =>
        [.. (await storage.Table<ProfileRow>().WhereAsync(profile => profile.PlayerId, player, MostProfilesEver)).OrderBy(profile => profile.ProfileId)];

    private async Task<IReadOnlyList<SlotRow>> SlotsOf(PlayerId player) =>
        await storage.Table<SlotRow>().WhereAsync(slot => slot.PlayerId, player, MostProfilesEver * Slots);
}
