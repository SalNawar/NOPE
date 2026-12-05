using System.Collections.Generic;

/// <summary>
/// One living tongue's real speech file (Assets/Resources/Speech/{tongueId}.json,
/// Saleh 2026-12-05): a JSON array of rows {"key", "en", "text"}. "key" is a
/// traveller line's lookup key (RealSpeech.Key; tools/speech/keys.json lists
/// them all), "en" is its English for the translator and the reviewer only, and
/// "text" is the line in the tongue with the key's placeholders. A blank text
/// is a line not translated yet: the cipher shows. Pure.
/// </summary>
public static class SpeechTable
{
    /// <summary>The file's rows as (key, en, text), in order; throws when the JSON is bad or is not an array of objects.</summary>
    public static List<(string key, string en, string text)> Rows(string json)
    {
        ContentNode root = ContentJson.Parse(json);
        if (root.Kind != ContentNodeKind.Array)
            throw new System.FormatException("a speech file is a JSON array");

        var rows = new List<(string key, string en, string text)>();
        foreach (ContentNode item in root.Items)
            rows.Add((item.Get("key")?.Text ?? string.Empty, item.Get("en")?.Text ?? string.Empty, item.Get("text")?.Text ?? string.Empty));
        return rows;
    }

    /// <summary>The file as RealSpeech reads it: key to text, for each row with a text (a later row of the same key wins).</summary>
    public static Dictionary<string, string> Parse(string json)
    {
        var table = new Dictionary<string, string>();
        foreach ((string key, string en, string text) in Rows(json))
            if (key.Length > 0 && !string.IsNullOrWhiteSpace(text))
                table[key] = text;
        return table;
    }
}
