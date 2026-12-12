using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace VSE.Core;

/// <summary>Makes mod-written custom data strings readable: pretty JSON, Base64 (optionally gzip/deflate) decoding.</summary>
public static class CustomDataView
{
    public sealed record View(string Kind, string Text, bool Decoded);

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Best readable form of a raw value. Kind is a short label like "JSON", "Base64 → JSON", "Text".</summary>
    public static View Decode(string raw)
    {
        raw ??= "";
        if (TryJson(raw, out var json)) return new("JSON", json, json != raw);
        if (TryBase64(raw, out var bytes))
        {
            string via = "Base64";
            bool packed = TryInflate(bytes, out var inflated, out var how);
            if (packed) { bytes = inflated; via += " + " + how; }
            if (TryUtf8(bytes, out var text))
            {
                if (TryJson(text, out var j)) return new(via + " → JSON", j, true);
                if (packed || LooksEncoded(raw) || CleanText(raw, text)) return new(via + " → " + Loc.T("Text", "Text"), text, true);
            }
            else if (packed || LooksEncoded(raw)) return new(via + " → " + Loc.T("Binär", "binary"), HexDump(bytes), true);
        }
        return new(Loc.T("Text", "Text"), raw, false);
    }

    // only call it Base64 when it clearly is (padding, + or /), so ids and plain words stay text
    private static bool LooksEncoded(string raw) { var t = raw.Trim(); return t.Length >= 12 && (t.EndsWith('=') || t.Contains('+') || t.Contains('/')); }
    // unpadded Base64 that decodes to clean readable text (no control chars, mostly letters/spaces)
    private static bool CleanText(string raw, string text)
    {
        var t = raw.Trim();
        if (t.Length < 16 || t.Length % 4 != 0 || text.Length == 0) return false;
        int good = 0;
        foreach (var c in text) { if (char.IsControl(c) && c is not ('\n' or '\r' or '\t')) return false; if (char.IsLetterOrDigit(c) || c is ' ' or '\n' or ',' or '.' or ':' or '=' or ';' or '"' or '{' or '}') good++; }
        return good >= text.Length * 0.85;
    }

    /// <summary>Short label for a list row, e.g. "JSON · 1.2 KB".</summary>
    public static string Summary(string raw)
    {
        raw ??= "";
        var kind = raw.Length > 200_000 ? Loc.T("Text", "Text") : Decode(raw).Kind;
        return kind + " · " + Size(Encoding.UTF8.GetByteCount(raw));
    }

    public static string Size(long b) => b < 1024 ? b + " B" : b < 1024 * 1024 ? (b / 1024.0).ToString("0.0", Loc.Cur) + " KB" : (b / 1048576.0).ToString("0.0", Loc.Cur) + " MB";

    /// <summary>All pairs as a JSON object; values that are JSON themselves are embedded as objects.</summary>
    public static string Export(IEnumerable<KeyValuePair<string, string>> pairs, string title)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteString("_source", title);
            w.WriteStartObject("raw");
            foreach (var kv in pairs) w.WriteString(kv.Key, kv.Value ?? "");
            w.WriteEndObject();
            w.WriteStartObject("decoded");
            foreach (var kv in pairs)
            {
                var v = Decode(kv.Value);
                if (v.Kind.EndsWith("JSON"))
                {
                    try { using var doc = JsonDocument.Parse(v.Text); w.WritePropertyName(kv.Key); doc.RootElement.WriteTo(w); continue; } catch { }
                }
                w.WriteString(kv.Key, v.Text);
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>Made-up mod entries for the screenshot self-test (--demo/--shots only, never saved).</summary>
    public static void AddDemoSamples(List<KeyValuePair<string, string>> list)
    {
        void Add(string k, string v) { if (!list.Any(x => x.Key == k)) list.Add(new(k, v)); }
        Add("example.questlog", "{\"version\":2,\"quests\":[{\"id\":\"elder_hunt\",\"done\":true},{\"id\":\"find_vegvisir\",\"done\":false,\"progress\":3}],\"lastTrader\":\"Haldor\"}");
        var gz = new MemoryStream();
        using (var z = new GZipStream(gz, CompressionLevel.SmallestSize, true))
            z.Write(Encoding.UTF8.GetBytes("{\"extraSkills\":{\"Fishing+\":12.5,\"Cooking+\":30.0},\"perks\":[\"steady_hands\",\"iron_stomach\"]}"));
        Add("example.skills", Convert.ToBase64String(gz.ToArray()));
        Add("example.settings", Convert.ToBase64String(Encoding.UTF8.GetBytes("autoSort=true\nhotbarRows=2\ntheme=dark")));
        Add("example.firstrun", "false");
    }

    private static bool TryJson(string s, out string pretty)
    {
        pretty = null;
        var t = s.TrimStart();
        if (t.Length < 2 || (t[0] != '{' && t[0] != '[')) return false;
        try
        {
            using var doc = JsonDocument.Parse(s, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            pretty = JsonSerializer.Serialize(doc.RootElement, Pretty);
            return true;
        }
        catch { return false; }
    }

    private static bool TryBase64(string s, out byte[] bytes)
    {
        bytes = null;
        var t = s.Trim();
        if (t.Length < 8) return false;
        bool url = false;
        foreach (var c in t)
        {
            if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '+' or '/' or '=' or '\r' or '\n') continue;
            if (c is '-' or '_') { url = true; continue; }
            return false;
        }
        // plain words / numbers are not Base64 worth decoding
        if (t.All(char.IsLetter) || t.All(char.IsDigit)) return false;
        if (url) t = t.Replace('-', '+').Replace('_', '/');
        t = t.Replace("\r", "").Replace("\n", "");
        if (t.Length % 4 != 0) t = t.PadRight(t.Length + (4 - t.Length % 4) % 4, '=');
        try { bytes = Convert.FromBase64String(t); return bytes.Length > 0; }
        catch { return false; }
    }

    private static bool TryInflate(byte[] b, out byte[] result, out string how)
    {
        result = null; how = null;
        try
        {
            if (b.Length > 2 && b[0] == 0x1F && b[1] == 0x8B) { result = Read(new GZipStream(new MemoryStream(b), CompressionMode.Decompress)); how = "gzip"; return true; }
            if (b.Length > 2 && b[0] == 0x78 && (b[0] * 256 + b[1]) % 31 == 0) { result = Read(new ZLibStream(new MemoryStream(b), CompressionMode.Decompress)); how = "zlib"; return true; }
        }
        catch { }
        return false;
    }

    private static byte[] Read(Stream s) { using (s) { var o = new MemoryStream(); s.CopyTo(o); return o.ToArray(); } }

    private static bool TryUtf8(byte[] b, out string text)
    {
        text = null;
        try { text = new UTF8Encoding(false, true).GetString(b); }
        catch { return false; }
        int bad = 0;
        foreach (var c in text) if (char.IsControl(c) && c is not ('\n' or '\r' or '\t')) bad++;
        return bad <= text.Length / 50;
    }

    private static string HexDump(byte[] b)
    {
        var sb = new StringBuilder();
        int n = Math.Min(b.Length, 4096);
        for (int i = 0; i < n; i += 16)
        {
            sb.Append(i.ToString("X6")).Append("  ");
            for (int j = 0; j < 16; j++) sb.Append(i + j < n ? b[i + j].ToString("X2") + " " : "   ");
            sb.Append(' ');
            for (int j = 0; j < 16 && i + j < n; j++) { var c = (char)b[i + j]; sb.Append(c is >= ' ' and < (char)127 ? c : '.'); }
            sb.Append('\n');
        }
        if (b.Length > n) sb.Append("… ").Append(Size(b.Length));
        return sb.ToString();
    }
}
