using Plus.Plugin;

namespace BuildBar;

/// <param name="Slot">The place in the bar, from 0.</param>
/// <param name="OfferId">The Builders Club offer. The hotel places it only when its Builders Club catalogue sells it, so a slot never costs credits.</param>
/// <param name="TypeId">The id that the client uses for the furni.</param>
/// <param name="Param">What the offer adds to the furni, such as a colour. Mostly empty.</param>
/// <param name="Direction">From 0 to 7, or -1 for the first direction of the furni.</param>
public sealed record SlotView(int Slot, int OfferId, int TypeId, bool Wall, string Param, int Direction, int State);

public sealed record ProfileView(int Id, string Name, IReadOnlyList<SlotView> Slots);

/// <param name="Error">Empty when the request worked. Else a short code such as <c>name_taken</c>. The client part turns it into a text.</param>
/// <param name="Active">The profile that the bar shows.</param>
public sealed record BarAnswer(string Error, IReadOnlyList<ProfileView> Profiles, int Active, int MostProfiles, int LongestName);

/// <summary>Asks for the profiles. A player without a profile gets a first one with this name.</summary>
[Message("buildbar.open")]
public sealed record OpenRequest(string FirstName) : IRequest<BarAnswer>;

/// <summary>Adds an empty profile and shows it.</summary>
[Message("buildbar.add")]
public sealed record AddRequest(string Name) : IRequest<BarAnswer>;

[Message("buildbar.rename")]
public sealed record RenameRequest(int ProfileId, string Name) : IRequest<BarAnswer>;

/// <summary>Removes a profile with its slots. The last profile stays.</summary>
[Message("buildbar.remove")]
public sealed record RemoveRequest(int ProfileId) : IRequest<BarAnswer>;

/// <summary>Shows another profile in the bar.</summary>
[Message("buildbar.select")]
public sealed record SelectRequest(int ProfileId) : IRequest<BarAnswer>;

/// <summary>Puts a furni in a slot, in the place of what is there.</summary>
[Message("buildbar.set_slot")]
public sealed record SetSlotRequest(int ProfileId, SlotView Furni) : IRequest<BarAnswer>;

[Message("buildbar.clear_slot")]
public sealed record ClearSlotRequest(int ProfileId, int Slot) : IRequest<BarAnswer>;

/// <summary>
/// The player places this furni from now on. The Builders Club places a furni on top of what is on the tile and in its first state,
/// so the plugin gives each placed furni its height and state after that.
/// </summary>
/// <param name="TypeId">0 when the player stops.</param>
[Message("buildbar.use")]
public sealed record UseMessage(int TypeId, bool HasHeight, double Height, int State);
