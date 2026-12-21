using Plus.Plugin;

namespace FriendCategoryPlugin;

public sealed record CategoryView(int Id, string Name);

/// <param name="Error">Empty when the request worked. Else a short code such as <c>name_taken</c>. The client part turns it into a text.</param>
/// <param name="Categories">The categories of the player after the request, in the order of the friend list.</param>
/// <param name="FriendCategoryId">The category of the friend that the request names. 0 is no category.</param>
/// <param name="MostCategories">How many categories a player may have.</param>
/// <param name="LongestName">How many characters a name may have.</param>
public sealed record CategoriesAnswer(string Error, IReadOnlyList<CategoryView> Categories, int FriendCategoryId, int MostCategories, int LongestName);

/// <summary>Asks for the categories of the player and the category of one friend.</summary>
[Message("friendcategories.list")]
public sealed record ListRequest(PlayerId Friend) : IRequest<CategoriesAnswer>;

/// <summary>Adds a category at the end of the list. When a friend is named, the friend moves into it.</summary>
[Message("friendcategories.add")]
public sealed record AddRequest(string Name, PlayerId Friend) : IRequest<CategoriesAnswer>;

[Message("friendcategories.rename")]
public sealed record RenameRequest(int CategoryId, string Name, PlayerId Friend) : IRequest<CategoriesAnswer>;

/// <summary>Removes a category. Its friends go back to no category.</summary>
[Message("friendcategories.remove")]
public sealed record RemoveRequest(int CategoryId, PlayerId Friend) : IRequest<CategoriesAnswer>;

/// <summary>Moves a friend into a category, or into no category with 0.</summary>
[Message("friendcategories.move")]
public sealed record MoveRequest(PlayerId Friend, int CategoryId) : IRequest<CategoriesAnswer>;

/// <summary>The player starts or stops typing a message to a friend in the console.</summary>
[Message("friendcategories.type")]
public sealed record TypeMessage(PlayerId Friend, bool Typing);

/// <summary>A friend starts or stops typing a message to this player.</summary>
[Message("friendcategories.typing")]
public sealed record TypingMessage(PlayerId Friend, string Name, bool Typing);
