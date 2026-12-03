using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vader.Core;

namespace Vader.App.ViewModels;

// The window's words in each UiLanguage. Polish and English live in code; the others are JSON laid over English
// (Languages/<code>.json, embedded), so a line a translation lacks stays English instead of breaking the window.
public static class Languages
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static UiTexts Texts(string code)
    {
        return code switch
        {
            "pl" => UiTexts.Polish,
            UiLanguage.English => UiTexts.English,
            _ => Translation(code) is { } json ? Over(UiTexts.English, json) : UiTexts.English,
        };
    }

    // English as the translations' source; tools and tests use it.
    public static string Json(UiTexts texts)
    {
        return JsonSerializer.Serialize(texts, Options);
    }

    public static string? Translation(string code)
    {
        using Stream? stream = typeof(Languages).Assembly.GetManifestResourceStream($"Languages.{code}.json");
        if (stream is null)
        {
            return null;
        }
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static UiTexts Over(UiTexts english, string translation)
    {
        JsonNode basis = JsonNode.Parse(Json(english))!;
        try
        {
            Merge(basis.AsObject(), JsonNode.Parse(translation)?.AsObject());
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return english;
        }
        return basis.Deserialize<UiTexts>(Options) ?? english;
    }

    // Objects merge key by key; anything else (a line, a list) is taken whole when its kind matches English's.
    private static void Merge(JsonObject basis, JsonObject? over)
    {
        foreach ((string key, JsonNode? value) in over ?? [])
        {
            if (value is null || basis[key] is not { } current || current.GetValueKind() != value.GetValueKind())
            {
                continue;
            }
            if (current is JsonObject inner && value is JsonObject innerOver)
            {
                Merge(inner, innerOver);
            }
            else
            {
                basis[key] = value.DeepClone();
            }
        }
    }
}
