using Xunit;

namespace Translator.Tests;

/// <summary>The client part computes the same hashes, so these values are fixed for both parts.</summary>
public sealed class TextHashTests
{
    [Theory]
    [InlineData("", "cbf29ce484222325")]
    [InlineData("a", "089be207b544f1e4")]
    [InlineData("Hello", "b0503845506340b7")]
    [InlineData("Grüße", "9fa840f85b31738e")]
    [InlineData("Hi \U0001F600", "5b53345e2c735c67")]
    [InlineData("One\nTwo", "fd073bc5800a9867")]
    public void TheHashIsFnv1aOverTheUtf16CodeUnits(string text, string hash)
    {
        Assert.Equal(hash, TextHash.Of(text));
        Assert.Equal(hash, TextHotels.HashOf(text));
    }

    [Fact]
    public void TheHashOfATextOf4000CharactersIsFixed()
    {
        var text = string.Concat(Enumerable.Repeat("ab cd ", 666)) + "abcd";

        Assert.Equal(4000, text.Length);
        Assert.Equal("66fa302ef4504251", TextHash.Of(text));
    }

    [Fact]
    public void HalfASurrogatePairIsHashedAsTheCodeUnitThatItIs() =>
        Assert.Equal("fd5fc3265acd736e", TextHash.Of("a\ud800b"));
}
