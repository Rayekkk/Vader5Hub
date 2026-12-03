using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;

namespace Vader.Tests;

public sealed partial class LanguageTests
{
    public static TheoryData<string> Translated => [.. UiLanguage.All.Select(l => l.Code).Where(c => c is not "en" and not "pl")];

    [Theory]
    [InlineData(null, "de", "de")]
    [InlineData(null, "ja", "en")]
    [InlineData("ru", "pl", "ru")]
    [InlineData("xx", "fr", "fr")]
    public void The_pick_wins_then_the_system_language_then_English(string? chosen, string system, string expected)
    {
        Assert.Equal(expected, UiLanguage.Resolve(chosen, system));
    }

    [Theory]
    [MemberData(nameof(Translated))]
    public void Every_translation_has_every_line_of_English_with_the_same_placeholders(string code)
    {
        JsonNode english = JsonNode.Parse(Languages.Json(UiTexts.English))!;
        JsonNode translation = JsonNode.Parse(Languages.Translation(code) ?? throw new InvalidOperationException($"{code}.json is not embedded."))!;
        var problems = new List<string>();

        Compare(english, translation, code, problems);

        Assert.Empty(problems);
        UiTexts texts = Languages.Texts(code);
        Assert.NotEqual(UiTexts.English.Overview, texts.Overview);
        Assert.StartsWith(code, texts.Profiles.CultureName, StringComparison.Ordinal);
    }

    [Fact]
    public void A_translation_missing_a_line_keeps_the_English_one()
    {
        UiTexts texts = Languages.Over(UiTexts.English, """{ "Overview": "Übersicht", "Battery": 5 }""");

        Assert.Equal("Übersicht", texts.Overview);
        Assert.Equal(UiTexts.English.Battery, texts.Battery);
        Assert.Equal(UiTexts.English.Device.Support.Check, texts.Device.Support.Check);
    }

    [Fact]
    public void The_language_row_offers_the_system_language_first_and_applies_a_pick_at_once()
    {
        var choice = new FakeChoice();
        var model = new LanguageViewModel(choice, SupportTexts.Polish);

        Assert.Equal("Systemowy (Deutsch)", model.Choices[0]);
        Assert.Equal(0, model.Index);

        model.Index = 2;

        Assert.Equal("pl", choice.Saved);
        Assert.Equal(1, choice.Applied);
        model.Index = 2;
        Assert.Equal(1, choice.Applied);
        model.Index = 0;
        Assert.Null(choice.Saved);
        Assert.Equal(2, choice.Applied);
    }

    private static void Compare(JsonNode english, JsonNode translation, string path, List<string> problems)
    {
        if (english is JsonObject a)
        {
            if (translation is not JsonObject b)
            {
                problems.Add($"{path}: not an object");
                return;
            }
            problems.AddRange(a.Select(p => p.Key).Except(b.Select(p => p.Key)).Select(k => $"{path}.{k}: missing"));
            problems.AddRange(b.Select(p => p.Key).Except(a.Select(p => p.Key)).Select(k => $"{path}.{k}: not in English"));
            foreach ((string key, JsonNode? value) in a)
            {
                if (value is not null && b[key] is { } other)
                {
                    Compare(value, other, $"{path}.{key}", problems);
                }
            }
        }
        else if (english is JsonArray list)
        {
            if (translation is not JsonArray otherList || otherList.Count != list.Count)
            {
                problems.Add($"{path}: list of another length");
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Compare(list[i]!, otherList[i]!, $"{path}[{i}]", problems);
            }
        }
        else if (english.GetValueKind() == System.Text.Json.JsonValueKind.String)
        {
            string from = english.GetValue<string>();
            string to = translation.GetValue<string>();
            if (!Placeholders(from).SequenceEqual(Placeholders(to)))
            {
                problems.Add($"{path}: placeholders differ");
            }
        }
    }

    private static IEnumerable<string> Placeholders(string text)
    {
        return Placeholder().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    private sealed class FakeChoice : ILanguageChoice
    {
        public string? Saved { get; private set; } = "unset";

        public string? Chosen => null;

        public string SystemLanguage => "de";

        public void Save(string? code)
        {
            Saved = code;
        }

        public int Applied { get; private set; }

        public void Apply()
        {
            Applied++;
        }
    }
}
