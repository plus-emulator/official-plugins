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
        AssertRead("%amount%fach Möbel", "%amount%fold furni", $"{Span("%amount%")}fach Möbel");

        AssertRead("%amount% Möbel", "%amount% furni", $"{Span("%amount%")}Möbel");
    }

    public static TheoryData<string, string, string> GluedByTheSource => new()
    {
        {
            "VIP: %months%m %days% left",
            $"VIP: {Span("%months%m")} {Span("%days%")}übrig",
            "VIP: %months%m %days% übrig"
        },
        {
            "VIP: %months%m %days%d for %name%",
            $"VIP: {Span("%months%m")} {Span("%days%d")} für {Span("%name%")}allein",
            "VIP: %months%m %days%d für %name% allein"
        },
        // One glued use in the text is enough for each use of that parameter.
        {
            "%count%chairs, %count% left for %name%",
            $"{Span("%count%")}Stühle, {Span("%count%")}übrig für {Span("%name%")}allein",
            "%count%Stühle, %count%übrig für %name% allein"
        },
        {
            "Room %floor%2000 of %name%",
            $"Raum {Span("%floor%")}B von {Span("%name%")}allein",
            "Raum %floor%B von %name% allein"
        },
        {
            "Speed {speed}x for {name}",
            $"Tempo {Span("{speed}x")} für {Span("{name}")}allein",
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

    public static TheoryData<string, string> Units => new()
    {
        {
            "Next sanction: %hours%h mute. Frank is worried.",
            $"Next sanction: {Span("%hours%h")} mute. Frank is worried."
        },
        { "%minutes%m ago", $"{Span("%minutes%m")} ago" },
        { "%amount%x furni", $"{Span("%amount%x")} furni" },
        { "Buy more (max %amount%x)", $"Buy more (max {Span("%amount%x")})" },
        { "HC %days%d %months%m", $"HC {Span("%days%d")} {Span("%months%m")}" },
        { "{count}x left", $"{Span("{count}x")} left" },
        { "Size %size%px.", $"Size {Span("%size%px")}." },
        { "Wait %time%sec, please", $"Wait {Span("%time%sec")}, please" },
        { "Take %n%2 x", $"Take {Span("%n%2")} x" },
        { "Осталось %hours%ч", $"Осталось {Span("%hours%ч")}" },
        { "Wait %hours%h & see", $"Wait {Span("%hours%h")} &amp; see" },
        { "<b>%hours%h</b> left", $"<b>{Span("%hours%h")}</b> left" },
    };

    [Theory]
    [MemberData(nameof(Units))]
    public void AShortUnitThatIsGluedToAParameterIsMarkedWithIt(string source, string prepared) =>
        Assert.Equal(prepared, HotelText.Prepare(source));

    public static TheoryData<string, string> NotUnits => new()
    {
        {
            "%amount%credits left, %hours%h mute",
            $"{Span("%amount%")}credits left, {Span("%hours%h")} mute"
        },
        { "%n%1000 or %days%d", $"{Span("%n%")}1000 or {Span("%days%d")}" },
        { "%name%'s room for %days%d", $"{Span("%name%")}'s room for {Span("%days%d")}" },
        { "%name% s and %days%d", $"{Span("%name%")} s and {Span("%days%d")}" },
        {
            "{name}'s {total}coins for {days}d",
            $"{Span("{name}")}'s {Span("{total}")}coins for {Span("{days}d")}"
        },
        { "%x%<b>h</b> and %days%d", $"{Span("%x%")}<b>h</b> and {Span("%days%d")}" },
        { "%a%-%b%items for %days%d", $"{Span("%a%-%b%")}items for {Span("%days%d")}" },
    };

    [Theory]
    [MemberData(nameof(NotUnits))]
    public void OnlyOneToThreeLettersOrDigitsThatAreGluedToAParameterAreAUnit(string source, string prepared) =>
        Assert.Equal(prepared, HotelText.Prepare(source));

    private const string Sanction = "Next sanction: %hours%h mute. Frank is worried.";

    public static TheoryData<string, string, string> ReadUnits => new()
    {
        { Sanction, $"Nächste Sanktion: {Span("%hours%h")} stumm.", "Nächste Sanktion: %hours%h stumm." },
        { Sanction, $"Nächste Sanktion: {Span("%hours%h")}stumm.", "Nächste Sanktion: %hours%h stumm." },
        { Sanction, $"{Span("%hours%h")}後にミュート", "%hours%h後にミュート" },
        { "%minutes%m ago", $"vor {Span("%minutes%m")}", "vor %minutes%m" },
        { "{count}x left", $"Noch {Span("{count}x")}übrig", "Noch {count}x übrig" },
        {
            "HC %days%d %months%m",
            $"HC: {Span("%months%m")}und {Span("%days%d")}",
            "HC: %months%m und %days%d"
        },
    };

    [Theory]
    [MemberData(nameof(ReadUnits))]
    public void AMarkedUnitStaysWithItsParameterAndTheWordAfterItGetsItsSpace(string source, string answer, string expected) =>
        AssertRead(expected, source, answer);

    public static TheoryData<string> AnswersWithAnotherUnit => new()
    {
        $"Nächste Sanktion: {Span("%hours%")}stumm.",
        $"Nächste Sanktion: {Span("%hours%")}h stumm.",
        $"Nächste Sanktion: {Span("%hours%")}Std stumm.",
        $"Nächste Sanktion: {Span("%hours%Std")} stumm.",
        $"Nächste Sanktion: {Span("%hours%m")} stumm.",
        "Nächste Sanktion: %hours%h stumm.",
    };

    [Theory]
    [MemberData(nameof(AnswersWithAnotherUnit))]
    public void AnAnswerThatLostMovedOrChangedAUnitIsNotUsed(string answer)
    {
        AssertRead("Nächste Sanktion: %hours%h stumm.", Sanction, $"Nächste Sanktion: {Span("%hours%h")} stumm.");

        Assert.Null(HotelText.Read(Sanction, answer));
    }

    public static TheoryData<string, string> Joined => new()
    {
        { "Showing %from%-%to% of %total%", $"Showing {Span("%from%-%to%")} of {Span("%total%")}" },
        { "%minLength%-%maxLength% characters.", $"{Span("%minLength%-%maxLength%")} characters." },
        { "%width%x%height% tiles", $"{Span("%width%x%height%")} tiles" },
        { "%a%%b% left", $"{Span("%a%%b%")} left" },
        { "%a%.%b% left", $"{Span("%a%.%b%")} left" },
        { "%a%_%b% left", $"{Span("%a%_%b%")} left" },
        { "%a%_to_%b% left", $"{Span("%a%_to_%b%")} left" },
        { "%a%-%b%-%c% left", $"{Span("%a%-%b%-%c%")} left" },
        { "%hours%h%minutes%m left", $"{Span("%hours%h%minutes%m")} left" },
        { "%from%-%to%m away", $"{Span("%from%-%to%m")} away" },
        { "<b>%from%-%to%</b> shown", $"<b>{Span("%from%-%to%")}</b> shown" },
        { "%a%-%b% and %c%-%d%", $"{Span("%a%-%b%")} and {Span("%c%-%d%")}" },
    };

    [Theory]
    [MemberData(nameof(Joined))]
    public void ParametersThatTouchOrAreJoinedLikeANameAreMarkedTogether(string source, string prepared) =>
        Assert.Equal(prepared, HotelText.Prepare(source));

    [Theory]
    [InlineData(" ")]
    [InlineData(" - ")]
    [InlineData("/")]
    [InlineData(":")]
    [InlineData(", ")]
    [InlineData("+")]
    [InlineData("\u2013")]
    [InlineData("<br>")]
    public void ParametersWithAnotherTextBetweenThemAreMarkedApart(string between) =>
        Assert.Equal(
            $"{Span("%a%")}{between}{Span("%b%")} of {Span("%c%-%d%")}",
            HotelText.Prepare($"%a%{between}%b% of %c%-%d%"));

    [Theory]
    [InlineData("{a}-{b}", "{a}", "-", "{b}")]
    [InlineData("{a}{b}", "{a}", "", "{b}")]
    [InlineData("%a%-{b}", "%a%", "-", "{b}")]
    [InlineData("{a}-%b%", "{a}", "-", "%b%")]
    public void ANameInBracesIsNeverJoined(string pair, string first, string between, string second) =>
        Assert.Equal(
            $"{Span(first)}{between}{Span(second)} of {Span("%c%-%d%")}",
            HotelText.Prepare($"{pair} of %c%-%d%"));

    private const string Showing = "Showing %from%-%to% of %total%";

    [Fact]
    public void AJoinedPairIsReadWithItsJoiningTextWhichMustStayAsItIs()
    {
        AssertRead(
            "Zeige %from%-%to% von %total%",
            Showing,
            $"Zeige {Span("%from%-%to%")} von {Span("%total%")}");

        Assert.Null(HotelText.Check(Showing, "Zeige %from%\u2013%to% von %total%"));
    }

    public static TheoryData<string> AnswersWithAnotherPair => new()
    {
        $"Zeige {Span("%from%\u2013%to%")} von {Span("%total%")}",
        $"Zeige {Span("%to%-%from%")} von {Span("%total%")}",
        $"Zeige {Span("%from%")}-{Span("%to%")} von {Span("%total%")}",
        $"Zeige {Span("%from%")}\u2013{Span("%to%")} von {Span("%total%")}",
        $"Zeige %from%-%to% von {Span("%total%")}",
    };

    [Theory]
    [MemberData(nameof(AnswersWithAnotherPair))]
    public void AnAnswerThatChangedAJoinedPairIsNotUsed(string answer)
    {
        AssertRead(
            "Zeige %from%-%to% von %total%",
            Showing,
            $"Zeige {Span("%from%-%to%")} von {Span("%total%")}");

        Assert.Null(HotelText.Read(Showing, answer));
    }

    public static TheoryData<string, string, string> ReadGroups => new()
    {
        {
            Showing,
            $"{Span("%from%-%to%")}von {Span("%total%")}Zeilen",
            "%from%-%to% von %total% Zeilen"
        },
        { "%a%-%b% items", $"{Span("%a%-%b%")}Stück", "%a%-%b% Stück" },
        { "%a%-%b%items", $"{Span("%a%-%b%")}Stück", "%a%-%b%Stück" },
        { "%from%-%to%m away", $"{Span("%from%-%to%m")}entfernt", "%from%-%to%m entfernt" },
    };

    [Theory]
    [MemberData(nameof(ReadGroups))]
    public void TheWordAfterAJoinedGroupGetsASpaceUnlessTheTextGluesOne(string source, string answer, string expected) =>
        AssertRead(expected, source, answer);

    [Fact]
    public void TheUnitOfAJoinedGroupCannotLeaveItsMark()
    {
        const string source = "%from%-%to%m away";
        AssertRead("%from%-%to%m entfernt", source, $"{Span("%from%-%to%m")} entfernt");

        Assert.Null(HotelText.Read(source, $"{Span("%from%-%to%")}m entfernt"));
    }

    public static TheoryData<string, string> UnspacedAfterAParameter => new()
    {
        { "欢迎%name%回来！", $"欢迎{Span("%name%")}回来！" },
        { "%name%来了。", $"{Span("%name%")}来了。" },
        { "%name%님이 입장했습니다", $"{Span("%name%")}님이 입장했습니다" },
        { "%name%さん", $"{Span("%name%")}さん" },
        { "%name%テ", $"{Span("%name%")}テ" },
        { "%name%ｻﾝ", $"{Span("%name%")}ｻﾝ" },
        { "สวัสดี %name%คะ", $"สวัสดี {Span("%name%")}คะ" },
        { "%name%ກ", $"{Span("%name%")}ກ" },
        { "%name%ក", $"{Span("%name%")}ក" },
        { "%name%က", $"{Span("%name%")}က" },
        { "%name%\U00020BB7", $"{Span("%name%")}\U00020BB7" },
        { "%count%x个", $"{Span("%count%")}x个" },
        { "%count%个x", $"{Span("%count%")}个x" },
        { "{name}님", $"{Span("{name}")}님" },
        { "%from%-%to%名", $"{Span("%from%-%to%")}名" },
    };

    [Theory]
    [MemberData(nameof(UnspacedAfterAParameter))]
    public void LettersOfAScriptWithoutSpacesAreNeverAUnit(string source, string prepared) =>
        Assert.Equal(prepared, HotelText.Prepare(source));

    [Fact]
    public void AnAnswerCanMarkOnlyTheParameterBeforeAnUnspacedWord() =>
        AssertRead("%name% ist da.", "%name%来了。", $"{Span("%name%")} ist da.");

    [Theory]
    [InlineData("%url%", "Open %url%")]
    [InlineData("%hours%h", "%hours%h left")]
    [InlineData("%hours%ч", "Осталось %hours%ч")]
    [InlineData("%days%d %hours%h %minutes%m", "HC %days%d %months%m")]
    [InlineData("%from%-%to%", "Showing %from%-%to% of %total%")]
    [InlineData("%a%and%b%", "%a% and %b%")]
    [InlineData("%width%x%height%", "%width%x%height% tiles")]
    [InlineData("{reason}", "Ban: {reason}")]
    [InlineData("{a}-{b}", "{a} to {b}")]
    [InlineData("%amount%x", "%amount%x furni")]
    [InlineData("(%seconds%s)", "Mute %m%m")]
    [InlineData("%a% - %b%", "%amount%credits left")]
    [InlineData("12 %count%", "%count%个")]
    [InlineData("%name%", "%name%来了。")]
    [InlineData("<b>%name%</b>", "<b>Note:</b> %name%")]
    [InlineData("<i>(%amount%x)</i>", "<i>%amount%x</i> furni")]
    [InlineData("<a href=\"event:help\">%name%</a>", "<a href=\"event:help\">Help</a> %name%")]
    [InlineData("<b>12</b>", "<b>12</b> ducks")]
    public void ATextNeedsAWordOfItsOwnToBeTranslated(string withoutWord, string withWord)
    {
        Assert.False(HotelText.CanTranslate(withoutWord));
        Assert.True(HotelText.CanTranslate(withWord));
    }
}
