using System.Windows.Documents;
using System.Xml.Linq;
using System.Xml;

namespace StickyNote;

internal static class RichText
{
    public static string Encode(FlowDocument doc)
    {
        IEnumerable<XElement> Blocks(BlockCollection blocks, bool bullet = false)
        {
            foreach (Block block in blocks)
            {
                if (block is Paragraph p)
                {
                    var line = new XElement(bullet ? "li" : "p");
                    Append(line, p.Inlines);
                    yield return bullet ? new XElement("ul", line) : line;
                }
                if (block is List list)
                    foreach (ListItem item in list.ListItems)
                        foreach (var child in Blocks(item.Blocks, true)) yield return child;
                if (block is Section section)
                    foreach (var child in Blocks(section.Blocks, bullet)) yield return child;
            }
        }
        return string.Join("\n", Blocks(doc.Blocks).Select(x => x.ToString(SaveOptions.DisableFormatting)));
    }

    public static string XmlText(string text) =>
        string.Concat(text.EnumerateRunes().Where(x => x.Value > 65535 || XmlConvert.IsXmlChar((char)x.Value)));

    static void Append(XElement line, InlineCollection inlines)
    {
        foreach (Inline inline in inlines)
        {
            if (inline is LineBreak) line.Add(new XElement("br"));
            if (inline is Span span) Append(line, span.Inlines);
            if (inline is not Run r || r.Text.Length == 0) continue;
            XNode x = new XText(XmlText(r.Text));
            if (r.FontWeight.ToOpenTypeWeight() >= 600) x = new XElement("b", x);
            if (r.FontStyle == FontStyles.Italic) x = new XElement("i", x);
            if (Has(r.TextDecorations, TextDecorationLocation.Underline)) x = new XElement("u", x);
            if (Has(r.TextDecorations, TextDecorationLocation.Strikethrough)) x = new XElement("s", x);
            line.Add(x);
        }
    }
    static bool Has(TextDecorationCollection? c, TextDecorationLocation l) => c?.Any(d => d.Location == l) == true;

    public static FlowDocument Decode(Note note)
    {
        var doc = new FlowDocument { PagePadding = new(0), TextAlignment = TextAlignment.Left };
        doc.Resources.Add(typeof(Paragraph), new Style(typeof(Paragraph)) { Setters = { new Setter(Block.MarginProperty, new Thickness(0, 0, 0, 3)) } });
        List? list = null;
        foreach (var x in note.Document().Elements())
        {
            var p = new Paragraph();
            foreach (var node in x.DescendantNodes())
            {
                if (node is XElement br && br.Name == "br") p.Inlines.Add(new LineBreak());
                if (node is not XText t) continue;
                var run = new Run(t.Value);
                var tags = t.Ancestors().Select(e => e.Name.LocalName).ToHashSet();
                if (tags.Contains("b")) run.FontWeight = FontWeights.Bold;
                if (tags.Contains("i")) run.FontStyle = FontStyles.Italic;
                var decorations = new TextDecorationCollection();
                if (tags.Contains("s")) decorations.Add(TextDecorations.Strikethrough[0]);
                if (tags.Contains("u")) decorations.Add(TextDecorations.Underline[0]);
                if (decorations.Count > 0) run.TextDecorations = decorations;
                p.Inlines.Add(run);
            }
            if (x.Name == "ul")
            {
                if (list == null)
                {
                    list = new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new(0), Padding = new(22, 0, 0, 0) };
                    doc.Blocks.Add(list);
                }
                list.ListItems.Add(new ListItem(p));
            }
            else
            {
                list = null;
                doc.Blocks.Add(p);
            }
        }
        if (doc.Blocks.Count == 0) doc.Blocks.Add(new Paragraph());
        return doc;
    }

    public static bool Active(RichTextBox box, int index)
    {
        var s = box.Selection;
        return index switch
        {
            0 => s.GetPropertyValue(TextElement.FontWeightProperty).Equals(FontWeights.Bold),
            1 => s.GetPropertyValue(TextElement.FontStyleProperty).Equals(FontStyles.Italic),
            2 or 3 => Has(s.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection,
                          index == 2 ? TextDecorationLocation.Underline : TextDecorationLocation.Strikethrough),
            _ => s.Start.Paragraph?.Parent is ListItem
        };
    }
    public static void Toggle(RichTextBox box, int index)
    {
        box.Focus();
        switch (index)
        {
            case 0: EditingCommands.ToggleBold.Execute(null, box); break;
            case 1: EditingCommands.ToggleItalic.Execute(null, box); break;
            case 4: EditingCommands.ToggleBullets.Execute(null, box); break;
            default:
                var set = new TextDecorationCollection();
                if (Active(box, 2) != (index == 2)) set.Add(TextDecorations.Underline[0]);
                if (Active(box, 3) != (index == 3)) set.Add(TextDecorations.Strikethrough[0]);
                box.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, set);
                break;
        }
    }
}
