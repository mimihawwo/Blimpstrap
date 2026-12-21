using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public enum FlagStatus { Accepted, Ignored, Unknown }

/// <summary>What is known about FastFlags, from Assets/flag-allowlist.json (Roblox's own published list).</summary>
public static class FlagCatalog
{
    public record Info(string Name, string? Type, string? Description);

    private static readonly Dictionary<string, Info> Allowed = new(StringComparer.Ordinal);
    public static string Checked { get; private set; } = "";
    public static string Source { get; private set; } = "";
    public static IEnumerable<Info> All => Allowed.Values;

    static FlagCatalog()
    {
        using var stream = typeof(FlagCatalog).Assembly.GetManifestResourceStream("flag-allowlist.json");
        if (stream is null) return;
        using var doc = JsonDocument.Parse(stream);
        Source = doc.RootElement.GetProperty("source").GetString() ?? "";
        Checked = doc.RootElement.GetProperty("checked").GetString() ?? "";
        foreach (var f in doc.RootElement.GetProperty("flags").EnumerateArray())
        {
            var name = f.GetProperty("name").GetString()!;
            Allowed[name] = new Info(name, Str(f, "type"), Str(f, "description"));
        }
        static string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    public static FlagStatus Status(string name) =>
        Allowed.Count == 0 ? FlagStatus.Unknown : Allowed.ContainsKey(name) ? FlagStatus.Accepted : FlagStatus.Ignored;

    public static string Label(FlagStatus s) => s switch
    {
        FlagStatus.Accepted => "Accepted by Roblox",
        FlagStatus.Ignored => "Needs Fleasion",
        _ => "Not checked",
    };
}

/// <summary>Result of reading pasted or imported FastFlag JSON, before anything is changed.</summary>
public class FlagImport
{
    public Dictionary<string, JsonNode> Added { get; } = new();
    public Dictionary<string, (string Old, JsonNode New)> Changed { get; } = new();
    public List<string> Same { get; } = new();
    public List<string> Duplicates { get; } = new();
    public List<string> Skipped { get; } = new();
    public int Ignored => Added.Keys.Concat(Changed.Keys).Count(k => FlagCatalog.Status(k) == FlagStatus.Ignored);

    /// <exception cref="FormatException">The text is not a JSON object.</exception>
    public static FlagImport Read(string text, JsonObject current)
    {
        text = text.Trim().TrimStart('\uFEFF');
        // people often paste the lines without the outer braces
        if (text.StartsWith('"')) text = "{" + text.TrimEnd(',') + "}";
        JsonDocument doc;
        try { doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException ex) { throw new FormatException($"This is not valid JSON (line {(ex.LineNumber ?? 0) + 1}).", ex); }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new FormatException("FastFlags must look like { \"FlagName\": \"value\" }.");

            var result = new FlagImport();
            var last = new Dictionary<string, JsonElement>();
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                var name = p.Name.Trim();
                if (name.Length == 0 || p.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Null)
                {
                    result.Skipped.Add(name.Length == 0 ? "(no name)" : name);
                    continue;
                }
                if (!last.TryAdd(name, p.Value))
                {
                    if (!result.Duplicates.Contains(name)) result.Duplicates.Add(name);
                    last[name] = p.Value; // JSON's usual rule: the last one counts
                }
            }
            foreach (var (name, value) in last)
            {
                var node = JsonNode.Parse(value.GetRawText())!; // keeps string, number and true/false as they were
                if (!current.TryGetPropertyValue(name, out var old) || old is null) result.Added[name] = node;
                else if (JsonNode.DeepEquals(old, node)) result.Same.Add(name);
                else result.Changed[name] = (Flags.Text(old), node);
            }
            return result;
        }
    }

    public void ApplyTo(JsonObject flags)
    {
        foreach (var (k, v) in Added) flags[k] = v.DeepClone();
        foreach (var (k, v) in Changed) flags[k] = v.New.DeepClone();
    }
}

/// <summary>Flag files of other launchers on this PC. Only read, never changed.</summary>
public static class OtherLaunchers
{
    public static List<(string Name, string File)> Find(string? localAppData = null)
    {
        var root = localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new[] { "Voidstrap", "Bloxstrap", "Corestrap", "Fishstrap" }
            .Select(n => (n, Path.Combine(root, n, "Modifications", "ClientSettings", "ClientAppSettings.json")))
            .Where(x => File.Exists(x.Item2)).ToList();
    }
}

public static class Flags
{
    public static string Text(JsonNode? node) => node switch
    {
        null => "",
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => node.ToJsonString(),
    };

    /// <summary>Keeps the JSON type of the old value where the new text allows it.</summary>
    public static JsonNode Retype(JsonNode? old, string text)
    {
        if (old is JsonValue v)
        {
            if (v.GetValueKind() is JsonValueKind.True or JsonValueKind.False && bool.TryParse(text, out var b)) return JsonValue.Create(b);
            if (v.GetValueKind() == JsonValueKind.Number)
            {
                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)) return JsonValue.Create(l);
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d)) return JsonValue.Create(d);
            }
        }
        return JsonValue.Create(text);
    }

    private static readonly string[] Prefixes = ["FFlag", "DFFlag", "SFFlag", "FInt", "DFInt", "SFInt", "FString", "DFString", "SFString", "FLog", "DFLog"];

    /// <summary>What is wrong with a flag typed by hand, or null. Same rules as Bloxstrap 2.9.1 (MIT).</summary>
    public static string? Problem(string name, string value)
    {
        var prefix = Prefixes.FirstOrDefault(p => name.StartsWith(p, StringComparison.Ordinal));
        if (prefix is null) return "The name must start with FFlag, DFInt, FString or another kind of flag.";
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) return "The name can only have letters, numbers and _.";
        var (number, onOff) = (prefix.EndsWith("Int"), prefix.EndsWith("Flag"));
        if (name.EndsWith("_PlaceFilter") || name.EndsWith("_DataCenterFilter"))
        {
            // the value, then the places it counts for: True;1818;2753915549
            var parts = value.Split(';');
            return parts.Length > 1 && parts[1..].All(p => p.Length > 0 && p.All(char.IsAsciiDigit)) && (Fits(parts[0]) || number && parts[0].Length == 0)
                ? null : "A filter needs a value and then place numbers, like True;1818.";
        }
        return Fits(value) ? null : number ? "The value must be a whole number." : "The value must be True or False.";

        bool Fits(string v) => number ? int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _) : !onOff || bool.TryParse(v, out _);
    }

    public static bool Is(JsonObject flags, string name, string value) =>
        flags.TryGetPropertyValue(name, out var n) && string.Equals(Text(n), value, StringComparison.OrdinalIgnoreCase);

    public static string Export(JsonObject flags) => flags.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
}
