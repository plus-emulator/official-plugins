using Xunit;

namespace Translator.Tests;

public sealed class HotelTextTests
{
    private static string Span(string parameter) => $"<span class=\"notranslate\">{parameter}</span>";

    /// <summary>Reads an answer and checks that the result also passes the check for saved translations.</summary>
    private static void AssertRead(string expected, string source, string answer)
    {
        var translation = HotelText.Read(source, answer);

        Assert.Equal(expected, translation);
        Assert.Equal(expected, HotelText.Check(source, translation!));
    }

    public static TheoryData<string, string, string> Glued => new()
    {
        {
            "You advanced to %achievement_name%!",
            $"Du bist zu {Span("%achievement_name%")}vorgekommen!",
            "Du bist zu %achievement_name% vorgekommen!"
        },
        {
            "The leaf package in your room was unlocked by %username%! Go to your room and check what's inside.",
            $"Das Blattpaket in deinem Zimmer wurde von {Span("%username%")}entriegelt! Geh in dein Zimmer und schau nach, was drin ist.",
            "Das Blattpaket in deinem Zimmer wurde von %username% entriegelt! Geh in dein Zimmer und schau nach, was drin ist."
        },
        {
            "Customize your horse with %productName%.",
            $"Passen Sie Ihr Pferd mit {Span("%productName%")}an.",
            "Passen Sie Ihr Pferd mit %productName% an."
        },
        {
            "Customize your horse with %productName%.",
            $"Atınızı {Span("%productName%")}ile özelleştirin.",
            "Atınızı %productName% ile özelleştirin."
        },
        {
            "Customize your horse with %productName%.",
            $"Testre szabhatod lovadat {Span("%productName%")}segítségével.",
            "Testre szabhatod lovadat %productName% segítségével."
        },
        { "Hello %name%!", $"Hallo {Span("%name%")}übrigens!", "Hallo %name% übrigens!" },
        { "Hello %name%!", $"Привет, {Span("%name%")}друг!", "Привет, %name% друг!" },
        { "Hello %name%!", $"Γεια σου {Span("%name%")}φίλε!", "Γεια σου %name% φίλε!" },
        { "Page %page% of the book", $"Seite {Span("%page%")}2 im Buch", "Seite %page% 2 im Buch" },
        { "Gift from %name% today", $"Geschenk von{Span("%name%")}heute", "Geschenk von%name% heute" },
        { "%name% and %name%", $"{Span("%name%")}und {Span("%name%")}zusammen", "%name% und %name% zusammen" },
        { "%a% gave %b% a gift", $"{Span("%a%")}schenkte {Span("%b%")}etwas", "%a% schenkte %b% etwas" },
        {
            "<b>Note:</b> unlocked by %username%!",
            $"<b>Hinweis:</b> von {Span("%username%")}entriegelt!",
            "<b>Hinweis:</b> von %username% entriegelt!"
        },
        { "Unlocked by {username}!", $"Von {Span("{username}")}entriegelt!", "Von {username} entriegelt!" },
    };

    [Theory]
    [MemberData(nameof(Glued))]
    public void AWordOrNumberThatIsGluedAfterAParameterGetsASpace(string source, string answer, string expected) =>
        AssertRead(expected, source, answer);

    [Theory]
    [InlineData(" da")]
    [InlineData("!")]
    [InlineData(", bis bald")]
    [InlineData(".")]
    [InlineData("?")]
    [InlineData(")")]
    [InlineData("-Paket")]
    [InlineData(":n")]
    [InlineData("")]
    public void NoSpaceComesBeforeASpaceAPunctuationMarkOrTheEnd(string next)
    {
        AssertRead($"Hallo %name%{next}", "Hello %name%", $"Hallo {Span("%name%")}{next}");

        AssertRead($"%other% da, %name%{next}", "Hello %name% and %other%", $"{Span("%other%")}da, {Span("%name%")}{next}");
    }

    [Fact]
    public void NoSpaceComesBeforeATag()
    {
        const string source = "Unlocked by <b>%username%</b> today";
        AssertRead(
            "Freigeschaltet von <b>%username%</b>heute",
            source,
            $"Freigeschaltet von <b>{Span("%username%")}</b>heute");

        AssertRead(
            "<b>%username%</b>heute für %name% allein",
            "<b>%username%</b> today for %name% only",
            $"<b>{Span("%username%")}</b>heute für {Span("%name%")}allein");
    }

    [Theory]
    [InlineData("で")]
    [InlineData("テ")]
    [InlineData("植")]
    [InlineData("的")]
    [InlineData("\U00020BB7")]
    [InlineData("님")]
    [InlineData("ไ")]
    [InlineData("ກ")]
    [InlineData("ក")]
    [InlineData("က")]
    public void NoSpaceComesBeforeAScriptThatIsWrittenWithoutSpacesOrAttachesParticles(string next)
    {
        AssertRead($"Hallo %name%{next}!", "Hello %name%!", $"Hallo {Span("%name%")}{next}!");

        AssertRead($"%name%{next} %other% ok", "Hello %name% from %other%", $"{Span("%name%")}{next} {Span("%other%")}ok");
    }

    [Fact]
    public void AJapaneseParticleStaysOnTheParameterAndAGermanWordDoesNot()
    {
        const string source = "Do you want to breed plants with %name%? You both get a new seed if you accept.";
        AssertRead(
            "%name%で植物を育てたいですか?受け入れれば二人とも新しい種をもらえます。",
            source,
            $"{Span("%name%")}で植物を育てたいですか?受け入れれば二人とも新しい種をもらえます。");

        AssertRead(
            "Möchtest du mit %name% Pflanzen züchten? Wenn du annimmst, bekommt ihr beide einen neuen Samen.",
            source,
            $"Möchtest du mit {Span("%name%")}Pflanzen züchten? Wenn du annimmst, bekommt ihr beide einen neuen Samen.");
    }

    [Fact]
    public void AParameterThatTheTextGluesItselfStaysGlued()
    {
        AssertRead("%amount%x Möbel", "%amount%x furni", $"{Span("%amount%")}x Möbel");

        AssertRead("%amount% Möbel", "%amount% furni", $"{Span("%amount%")}Möbel");
    }

    public static TheoryData<string, string, string> GluedByTheSource => new()
    {
        {
            "VIP: %months%m %days% left",
            $"VIP: {Span("%months%")}m {Span("%days%")}übrig",
            "VIP: %months%m %days% übrig"
        },
        {
            "VIP: %months%m %days%d for %name%",
            $"VIP: {Span("%months%")}Mon. {Span("%days%")}d für {Span("%name%")}allein",
            "VIP: %months%Mon. %days%d für %name% allein"
        },
        // One glued use in the text is enough for each use of that parameter.
        {
            "%count%x chair, %count% left for %name%",
            $"{Span("%count%")}x Stuhl, {Span("%count%")}übrig für {Span("%name%")}allein",
            "%count%x Stuhl, %count%übrig für %name% allein"
        },
        {
            "Room %floor%2 of %name%",
            $"Raum {Span("%floor%")}B von {Span("%name%")}allein",
            "Raum %floor%B von %name% allein"
        },
        {
            "Speed {speed}x for {name}",
            $"Tempo {Span("{speed}")}x für {Span("{name}")}allein",
            "Tempo {speed}x für {name} allein"
        },
    };

    [Theory]
    [MemberData(nameof(GluedByTheSource))]
    public void OnlyAParameterThatTheTextDoesNotGlueGetsASpace(string source, string answer, string expected) =>
        AssertRead(expected, source, answer);

    [Theory]
    [InlineData("Ends {expiryDate}", "Ends <span class=\"notranslate\">{expiryDate}</span>")]
    [InlineData("{0} of {a.b_c-d}", "<span class=\"notranslate\">{0}</span> of <span class=\"notranslate\">{a.b_c-d}</span>")]
    [InlineData("%name% has {count} coins", "<span class=\"notranslate\">%name%</span> has <span class=\"notranslate\">{count}</span> coins")]
    [InlineData("A <3 {name}", "A &lt;3 <span class=\"notranslate\">{name}</span>")]
    [InlineData(
        "<a href=\"event:shop/{id}\">Buy {item}</a>",
        "<a href=\"event:shop/{id}\">Buy <span class=\"notranslate\">{item}</span></a>")]
    [InlineData("Use { } or {a b} or {} with {key}", "Use { } or {a b} or {} with <span class=\"notranslate\">{key}</span>")]
    public void ANameInBracesIsMarkedToStayAsItIs(string source, string prepared)
    {
        Assert.True(HotelText.CanTranslate(source));
        Assert.Equal(prepared, HotelText.Prepare(source));
    }

    [Fact]
    public void ANameInBracesDoesNotMakeATextWithALogicValueTranslatable()
    {
        Assert.False(HotelText.CanTranslate("Cost ${price} for {name}"));
        Assert.False(HotelText.CanTranslate("Say %{word} to {name}"));
        Assert.True(HotelText.CanTranslate("Say hello to {name}"));
        Assert.Equal($"Say hello to {Span("{name}")}", HotelText.Prepare("Say hello to {name}"));
    }

    private const string Banned = "You were banned: {reason}. Ends {expiryDate}.";

    [Fact]
    public void TheMarksAroundANameInBracesAreRemovedAndTheNamesCanChangeTheirPlace()
    {
        AssertRead(
            "Du wurdest gebannt: {reason}. Endet am {expiryDate}.",
            Banned,
            $"Du wurdest gebannt: {Span("{reason}")}. Endet am {Span("{expiryDate}")}.");

        AssertRead(
            "Bis {expiryDate} gebannt: {reason}.",
            Banned,
            $"Bis {Span("{expiryDate}")} gebannt: {Span("{reason}")}.");
    }

    public static TheoryData<string> AnswersWithOtherNames => new()
    {
        "Gebannt: {grund}. Bis {expiryDate}.",
        $"Gebannt: {Span("{grund}")}. Bis {Span("{expiryDate}")}.",
        "Gebannt: {reason}. Bis {expiryDate}.",
        $"Gebannt: {Span("{reason}")}. Bis bald.",
        $"Gebannt: {Span("{reason}")}. Bis {Span("{reason}")}.",
        $"Gebannt: {Span("{Reason}")}. Bis {Span("{expiryDate}")}.",
    };

    [Theory]
    [MemberData(nameof(AnswersWithOtherNames))]
    public void AnAnswerWithoutExactlyTheMarkedNamesInBracesIsNotUsed(string answer)
    {
        AssertRead(
            "Gebannt: {reason}. Bis {expiryDate}.",
            Banned,
            $"Gebannt: {Span("{reason}")}. Bis {Span("{expiryDate}")}.");

        Assert.Null(HotelText.Read(Banned, answer));
    }

    [Theory]
    [InlineData(Banned, "Du wurdest gebannt: {grund}. Endet am {expiryDate}.")]
    [InlineData(Banned, "Du wurdest gebannt: {reason}. Endet bald.")]
    [InlineData("Type { to open {menu}", "Tippe {x} um {menu} zu öffnen")]
    [InlineData("{a} or {a} and {b}", "{a} oder {b} und {b}")]
    [InlineData("{Name} is here", "{name} ist da")]
    public void ATranslationWithOtherNamesInBracesThanTheTextIsNotUsable(string source, string translation) =>
        Assert.Null(HotelText.Check(source, translation));

    [Fact]
    public void BracesWithoutANameFollowOnlyTheRuleForTheirNumber()
    {
        const string source = "Press {a b} for {key}";

        Assert.Equal("Drücke {a c} für {key}", HotelText.Check(source, "Drücke {a c} für {key}"));
        Assert.Equal("{key}: {a b} drücken", HotelText.Check(source, "{key}: {a b} drücken"));
        Assert.Null(HotelText.Check(source, "Drücke {a b} { } für {key}"));
        Assert.Null(HotelText.Check(source, "Drücke {a b} für {taste}"));
    }
}
