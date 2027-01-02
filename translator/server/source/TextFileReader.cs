using System.Text.Json;

namespace Translator;

/// <summary>Why the plugin does not read a file to its end.</summary>
public sealed class TextFileException(string reason) : Exception(reason)
{
    public static TextFileException TooLong() => new($"a value, a name or a comment in it is too long. The most is {TextFileReader.LongestValue / 1024 / 1024} MB");
}

/// <summary>
/// Finds the texts in the JSON of a file that comes in pieces: the values of a flat object, and the names and descriptions
/// of furniture data and product data.
/// </summary>
public sealed class TextFileReader(Action<string> found)
{
    /// <summary>The most bytes of a value, a name or a comment. The whole of it must be in memory at once.</summary>
    public const int LongestValue = 1024 * 1024;

    // A character has at most 6 bytes in JSON.
    private const int LongestBytes = 6 * HotelText.LongestSource;

    private JsonReaderState _state = new(new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });
    private bool _isAtStart = true;

    /// <summary>The name of the list that the object of this moment can have: furnitype or product.</summary>
    private string? _list;
    private bool _isInList;
    private bool _isBeforeText;

    /// <summary>Reads the next piece and returns how many of its bytes are done. The rest must come again at the start of the next piece.</summary>
    /// <exception cref="JsonException">The file is not correct JSON.</exception>
    /// <exception cref="TextFileException">The piece has a value, a name or a comment that is too long.</exception>
    public int Read(ReadOnlySpan<byte> piece, bool isLast)
    {
        var mark = _isAtStart && piece.StartsWith("\uFEFF"u8) ? 3 : 0;
        _isAtStart = false;
        var reader = new Utf8JsonReader(piece[mark..], isLast, _state);

        while (reader.Read()) {
            if (reader.ValueSpan.Length > LongestValue) {
                throw TextFileException.TooLong();
            }

            if (reader.TokenType == JsonTokenType.Comment) {
                continue;
            }

            if (reader.TokenType == JsonTokenType.String && _isBeforeText && reader.ValueSpan.Length <= LongestBytes) {
                Add(ref reader);
            }

            _isBeforeText = reader.TokenType == JsonTokenType.PropertyName && IsNameOfText(ref reader);
        }

        _state = reader.CurrentState;

        return mark + (int)reader.BytesConsumed;
    }

    private bool IsNameOfText(ref Utf8JsonReader name)
    {
        switch (name.CurrentDepth) {
            case 1:
                _list = name.ValueTextEquals("roomitemtypes") || name.ValueTextEquals("wallitemtypes") ? "furnitype" : name.ValueTextEquals("productdata") ? "product" : null;
                _isInList = false;

                return true;
            case 2:
                _isInList = _list != null && name.ValueTextEquals(_list);

                return false;
            case 4:
                return _isInList && (name.ValueTextEquals("name") || name.ValueTextEquals("description"));
            default:
                return false;
        }
    }

    private void Add(ref Utf8JsonReader value)
    {
        string text;

        try {
            text = value.GetString()!;
        }
        catch (InvalidOperationException) {
            // The value is not correct Unicode. The other texts of the file still count.
            return;
        }

        // The client reads a backslash and an n in a flat file as a line break.
        found(value.CurrentDepth == 1 ? text.Replace("\\n", "\n") : text);
    }
}
