using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace StickyNote;

internal sealed class Placement
{
    public double X { get; set; } = double.NaN;
    public double Y { get; set; } = double.NaN;
    public double W { get; set; } = 340;
    public double H { get; set; } = 310;
    public bool Open { get; set; }
    public bool Pinned { get; set; }
}

internal sealed class Note
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset Edited { get; set; } = DateTimeOffset.UtcNow;
    public int Color { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "<p />";
    public List<string> Images { get; set; } = [];
    public bool Deleted { get; set; }
    public Placement Window { get; set; } = new();
    public string? BaseSha { get; set; }
    public bool Dirty { get; set; } = true;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Path => $"notes/{Id}.md";
    public XElement Document() => XElement.Parse("<div>" + Body + "</div>", LoadOptions.PreserveWhitespace);
    public string Preview() => string.Join("\n", Document().Elements().Select(x =>
        (x.Name == "ul" ? "• " : "") + x.Value)).Trim();

    public string Markdown()
    {
        string header = $"<!-- StickyNote/1 {Edited:O} {Color} {(Deleted ? "deleted" : "active")} -->\n";
        if (Deleted) return header;
        // Older clients can still display the title as a bold first paragraph.
        string title = Title.Length == 0 ? "" :
            new XElement("p", new XComment("StickyNote title"), new XElement("b", Title))
                .ToString(SaveOptions.DisableFormatting) + "\n";
        return header + string.Concat(Images.Select(id => $"![image](../assets/{id}.png)\n\n")) + title + Body + "\n";
    }

    public static Note Read(string id, string sha, string md)
    {
        var m = Regex.Match(md, @"\A<!-- StickyNote/1 ([^ ]+) ([0-6]) (active|deleted) -->\r?\n");
        if (!m.Success || !Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid note format");
        var n = new Note
        {
            Id = id,
            BaseSha = sha,
            Dirty = false,
            Edited = DateTimeOffset.ParseExact(m.Groups[1].Value, "O", null),
            Color = int.Parse(m.Groups[2].Value),
            Deleted = m.Groups[3].Value == "deleted"
        };
        if (n.Deleted) return n;
        string body = md[m.Length..];
        while (Regex.Match(body, @"\A!\[image\]\(\.\./assets/([a-f0-9]{64})\.png\)\r?\n\r?\n") is { Success: true } img)
        {
            n.Images.Add(img.Groups[1].Value);
            body = body[img.Length..];
        }
        n.Body = body.Trim();
        n.ExtractTitle();
        var doc = n.Document();
        if (!doc.HasElements || doc.Descendants().Any(x =>
            x.Name.ToString() is not ("p" or "ul" or "li" or "b" or "i" or "u" or "s" or "br") || x.HasAttributes))
            throw new InvalidDataException("Unsupported note markup");
        return n;
    }

    // Also handles notes previously downloaded into the local cache by older versions.
    public void ExtractTitle()
    {
        if (Title.Length != 0 || !Body.StartsWith("<p><!--StickyNote title-->", StringComparison.Ordinal)) return;
        var title = Regex.Match(Body, @"\A<p><!--StickyNote title--><b>[^<]*</b></p>\r?\n");
        if (!title.Success) return;
        Title = XElement.Parse(title.Value, LoadOptions.PreserveWhitespace).Value.ReplaceLineEndings(" ");
        Body = Body[title.Length..];
    }
}

internal sealed class State
{
    public List<Note> Notes { get; set; } = [];
    public Placement Home { get; set; } = new() { W = 390, H = 580, Open = true };
    public bool ConfirmDelete { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;
    public int Theme { get; set; }
    public int FontSize { get; set; } = 16;
    public string? Account { get; set; }
    public long UserId { get; set; }
    public long RepoId { get; set; }
    public bool Sync { get; set; }
    public DateTimeOffset? LastSync { get; set; }
}

internal sealed class Store
{
    static readonly JsonSerializerOptions Json = new() { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    readonly string file;
    readonly string assets;
    public State Data { get; }
    public Store(string root)
    {
        file = Path.Combine(root, "notes.json");
        assets = Path.Combine(root, "assets");
        Directory.CreateDirectory(assets);
        Data = File.Exists(file) ? JsonSerializer.Deserialize<State>(File.ReadAllBytes(file), Json)
            ?? throw new InvalidDataException(file) : new();
        foreach (var note in Data.Notes) note.ExtractTitle();
    }

    public void Save()
    {
        string tmp = file + ".tmp";
        using (var f = File.Create(tmp))
        {
            JsonSerializer.Serialize(f, Data, Json);
            f.Flush(true);
        }
        if (File.Exists(file)) File.Replace(tmp, file, file + ".bak");
        else File.Move(tmp, file);
    }

    public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    public string Asset(string id)
    {
        if (!Regex.IsMatch(id, @"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
        return Path.Combine(assets, id + ".png");
    }
    public string PutImage(byte[] png, string? expected = null)
    {
        var id = Hash(png);
        if (expected != null && expected != id) throw new InvalidDataException("Image checksum mismatch");
        string path = Asset(id);
        if (!File.Exists(path))
        {
            File.WriteAllBytes(path + ".tmp", png);
            File.Move(path + ".tmp", path);
        }
        return id;
    }
    public string Import(BitmapSource source)
    {
        double scale = Math.Min(1, 2560d / Math.Max(source.PixelWidth, source.PixelHeight));
        if (scale < 1) source = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return PutImage(stream.ToArray());
    }
    public BitmapImage Load(string id, int width = 0)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(Asset(id));
        image.DecodePixelWidth = width;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
