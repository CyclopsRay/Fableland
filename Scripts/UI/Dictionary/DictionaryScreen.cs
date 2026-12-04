using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fableland.Data.DictionaryData;
using Godot;

namespace Fableland.UI;

/// <summary>
/// The dictionary's viewer, in its PLACEHOLDER look (Docs/Dictionary.gdd §5, T60 §5): five tabs, a list,
/// and a detail pane with every field of the entry — the abilities with their empty label rows — over the
/// numbers as a tree with units. The default theme and no art; Esc (or Back) returns. It exists so the owner
/// and QA can read the content in the game: its look is the owner's to design.
/// Opened over the title screen from the dictionary icon (<c>MenuController</c>).
/// </summary>
public partial class DictionaryScreen : Control
{
    // Fields drawn at the top, or in a section of their own; every other field is listed generically.
    private static readonly HashSet<string> Placed = new(StringComparer.Ordinal)
    {
        "id", "kind", "name", "altNames", "epithet", "summary", "description", "lore", "status", "numbers",
        "abilities", "phases", "laws", "related", "art", "sources", "levels",
    };

    private sealed class Page
    {
        public ItemList List;
        public TextureRect Picture;
        public RichTextLabel Words;
        public Tree Numbers;
        public List<DictionaryEntry> Entries;
    }

    private DictionaryBook _book;
    private TabContainer _tabs;
    private readonly Dictionary<string, Page> _pages = new(StringComparer.Ordinal);

    /// <summary>Opens the dictionary over <paramref name="owner"/> (the title screen).</summary>
    public static DictionaryScreen Open(Node owner)
    {
        // Its own canvas layer, so it covers the whole title, the debug toggle's autoload layer too
        // (layer 1), and stays under the pause menu's (100).
        var layer = new CanvasLayer { Name = "DictionaryLayer", Layer = 90 };
        owner.AddChild(layer);
        var screen = new DictionaryScreen { Name = "DictionaryScreen" };
        layer.AddChild(screen);
        return screen;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        _book = DictionaryBook.Load(ResDataFiles.Instance);

        // The default theme's panel is translucent: an opaque backdrop keeps the title's art out of the text.
        var backdrop = new ColorRect { Color = new Color(0.10f, 0.10f, 0.12f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new Panel { MouseFilter = MouseFilterEnum.Stop };
        AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 12);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        margin.AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);
        var title = new Label { Text = "Dictionary" };
        title.AddThemeFontSizeOverride("font_size", 22);
        header.AddChild(title);
        header.AddChild(new Label
        {
            Text = $"   {_book.Entries.Count} entries  ·  a placeholder look: the dictionary's design is still to come",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Modulate = new Color(1f, 1f, 1f, 0.6f),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var back = new Button { Text = "Back (Esc)" };
        back.Pressed += Close;
        header.AddChild(back);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(_tabs);
        foreach (DictionaryKind kind in DictionaryBook.Kinds) BuildPage(kind);

        if (_book.Problems.Count > 0)
        {
            root.AddChild(new Label
            {
                Text = "Unreadable entries: " + string.Join("; ", _book.Problems),
                Modulate = new Color(1f, 0.55f, 0.45f),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });
        }

        UiCues.MarkBack(back);
        UiCues.Attach(this);
    }

    public override void _Input(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    private void Close()
    {
        if (GetParent() is CanvasLayer layer && layer.Name == "DictionaryLayer") layer.QueueFree();
        else QueueFree();
    }

    /// <summary>Shows one entry (the check's screenshots, and anyone linking into the dictionary).</summary>
    public bool SelectEntry(string kind, string id)
    {
        if (!_pages.TryGetValue(kind, out Page page)) return false;
        int index = page.Entries.FindIndex(e => string.Equals(e.Id, id, StringComparison.Ordinal));
        if (index < 0) return false;
        _tabs.CurrentTab = DictionaryBook.Kinds.ToList().FindIndex(k => k.Kind == kind);
        page.List.Select(index);
        page.List.EnsureCurrentIsVisible();
        ShowEntry(page, index);
        return true;
    }

    /// <summary>Scrolls a page's words to the first line holding <paramref name="text"/> (the check's pictures).</summary>
    public bool ScrollWordsTo(string kind, string text)
    {
        if (!_pages.TryGetValue(kind, out Page page)) return false;
        string parsed = page.Words.GetParsedText();
        int at = parsed.IndexOf(text, StringComparison.Ordinal);
        if (at < 0) return false;
        page.Words.ScrollToParagraph(parsed[..at].Count(c => c == '\n'));
        return true;
    }

    private void BuildPage(DictionaryKind kind)
    {
        var split = new HSplitContainer { Name = kind.Title };
        _tabs.AddChild(split);
        var list = new ItemList
        {
            CustomMinimumSize = new Vector2(250f, 0f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            FixedIconSize = new Vector2I(32, 32),   // an entry's art.icon, small beside its name
        };
        split.AddChild(list);
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddChild(right);
        // The entry's art.picture at the top of its page (v0.17, the owner's v16-look); hidden when it has none.
        var picture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            CustomMinimumSize = new Vector2(0f, 150f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Visible = false,
        };
        right.AddChild(picture);
        var words = new RichTextLabel
        {
            BbcodeEnabled = true,
            SelectionEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 2.2f,
            CustomMinimumSize = new Vector2(320f, 180f),
        };
        right.AddChild(words);
        var numbers = new Tree
        {
            Columns = 2,
            HideRoot = true,
            ColumnTitlesVisible = true,
            // The words take about two thirds of the height, the numbers the rest.
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1f,
            CustomMinimumSize = new Vector2(0f, 160f),
        };
        numbers.SetColumnTitle(0, "Numbers");
        numbers.SetColumnTitle(1, "Value");
        numbers.SetColumnExpandRatio(0, 2);
        numbers.SetColumnExpandRatio(1, 1);
        right.AddChild(numbers);

        var page = new Page
        {
            List = list, Picture = picture, Words = words, Numbers = numbers,
            Entries = _book.OfKind(kind.Kind, DictionaryRegistry.Order(kind.Kind)),
        };
        _pages[kind.Kind] = page;
        foreach (DictionaryEntry entry in page.Entries) list.AddItem(entry.Name ?? entry.FileName, Art(entry, "icon"));
        list.ItemSelected += index => ShowEntry(page, (int)index);
        if (page.Entries.Count == 0)
        {
            words.Text = "No entries yet.";
            return;
        }
        list.Select(0);
        ShowEntry(page, 0);
    }

    private void ShowEntry(Page page, int index)
    {
        if (index < 0 || index >= page.Entries.Count) return;
        DictionaryEntry entry = page.Entries[index];
        NumbersResult numbers = DictionaryNumbers.Resolve(entry.NumbersSource);
        Texture2D picture = Art(entry, "picture");
        page.Picture.Texture = picture;
        page.Picture.Visible = picture != null;
        page.Words.Text = Words(entry, numbers);
        page.Words.ScrollToLine(0);
        FillNumbers(page.Numbers, entry, numbers);
    }

    /// <summary>An entry's art (<c>picture</c> or <c>icon</c>), or null when it has none or the file is not there.</summary>
    private static Texture2D Art(DictionaryEntry entry, string which)
    {
        string path = entry.Data["art"]?[which]?.ToString();
        return !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    // ── The words ─────────────────────────────────────────────────────────────────────────

    // A field that names another entry, and that entry's kind: shown by its name and its other names
    // (Sifu Pangda's home reads "Banboo Maze (also Wulin (武林), Wu Lin)", the owner's v16-homes).
    private static readonly Dictionary<string, string> References = new(StringComparer.Ordinal)
    {
        ["homeRealm"] = "realm", ["realm"] = "realm", ["protagonist"] = "protagonist", ["boss"] = "boss",
        ["owner"] = "protagonist", ["fieldsKitOf"] = "boss", ["signatureItems"] = "item", ["miniBosses"] = "boss",
        ["foes"] = "foe", ["subRealms"] = "realm",
    };

    private string Words(DictionaryEntry entry, NumbersResult numbers)
    {
        JsonObject tree = numbers.Tree;
        var sb = new StringBuilder();
        JsonObject d = entry.Data;
        sb.Append("[font_size=24][b]").Append(Esc(entry.Name)).Append("[/b][/font_size]\n");
        if (d["epithet"] is JsonValue epithet && epithet.ToString().Length > 0) sb.Append("[i]").Append(Esc(epithet.ToString())).Append("[/i]\n");
        if (d["altNames"] is JsonArray alt && alt.Count > 0) sb.Append("Also: ").Append(Esc(string.Join(" · ", alt.Select(a => a?.ToString())))).Append('\n');
        sb.Append(Faint($"{entry.Kind.Kind} · id {entry.Id} · {Status(entry.Status)}")).Append("\n\n");
        if (entry.Summary != null) sb.Append("[b]").Append(Text(entry.Summary, tree)).Append("[/b]\n\n");
        if (d["description"]?.ToString() != entry.Summary) Para(sb, null, d["description"], tree);   // an item's is its summary
        Para(sb, "Lore", d["lore"], tree);

        foreach (KeyValuePair<string, JsonNode> pair in d)
        {
            if (Placed.Contains(pair.Key) || pair.Value == null) continue;
            sb.Append("[b]").Append(Esc(Title(pair.Key))).Append(":[/b] ").Append(FieldValue(pair.Key, pair.Value, tree)).Append('\n');
        }
        sb.Append('\n');

        if (d["levels"] is JsonObject levels) Para(sb, "Levels", levels["description"], tree);
        if (d["laws"] is JsonArray laws) Named(sb, laws.Count == 0 ? "Laws: none" : "Laws", laws, tree);
        if (d["phases"] is JsonArray phases && phases.Count > 0) Named(sb, "Phases", phases, tree);
        // A player's key only on a protagonist: a boss's brain presses its buttons, not the player.
        if (d["abilities"] is JsonArray abilities) Abilities(sb, abilities, tree, showKeys: entry.Kind.Kind == "protagonist");

        if (d["related"] is JsonArray related && related.Count > 0)
            sb.Append("[b]Related:[/b] ").Append(Esc(string.Join(", ", related.Select(r => r?.ToString())))).Append('\n');
        if (d["art"] is JsonObject art && art.Any(p => p.Value != null))
            sb.Append(Faint("Art: " + string.Join(", ", art.Where(p => p.Value != null).Select(p => $"{p.Key} {p.Value}")))).Append('\n');
        sb.Append(Faint("Numbers from: " + (entry.NumbersSource ?? "none") + NumbersNote(numbers))).Append('\n');
        if (d["sources"] is JsonArray sources && sources.Count > 0)
            sb.Append(Faint("Sources: " + string.Join("; ", sources.Select(s => s?.ToString())))).Append('\n');
        return sb.ToString();
    }

    private static void Abilities(StringBuilder sb, JsonArray abilities, JsonObject tree, bool showKeys)
    {
        sb.Append("[font_size=19][b]Abilities[/b][/font_size]\n");
        foreach (JsonNode node in abilities)
        {
            if (node is not JsonObject a) continue;
            string slot = a["slot"]?.ToString() ?? "?";
            string input = a["input"]?.ToString();
            string keys = string.IsNullOrEmpty(input) ? "" : showKeys ? $"  ·  {input} ({ControlsCard.KeysOf(input)})" : $"  ·  {input}";
            sb.Append("[b]").Append(Esc(SlotName(slot))).Append(" — ").Append(Esc(a["name"]?.ToString())).Append("[/b]");
            sb.Append(Faint(keys + (a["status"] is JsonValue s && s.ToString().Length > 0 ? "  ·  " + Status(s.ToString()) : "")
                            + (a["unlock"] is JsonValue u && u.ToString().Length > 0 ? "  ·  unlocks: " + Unlock(u.ToString()) : "")
                            + (a["numbers"] is JsonValue n ? "  ·  numbers: " + n : ""))).Append('\n');
            sb.Append(Text(a["description"]?.ToString(), tree)).Append('\n');
            if (a["parts"] is JsonArray parts)
                foreach (JsonNode part in parts)
                    sb.Append("    • [b]").Append(Esc(part?["name"]?.ToString())).Append(":[/b] ").Append(Text(part?["description"]?.ToString(), tree)).Append('\n');
            if (a["lore"] is JsonValue lore && lore.ToString().Length > 0) sb.Append("    [i]").Append(Text(lore.ToString(), tree)).Append("[/i]\n");
            // A label is a picture (2026-12-04: the skill labels, black and greys only); shown as it is.
            JsonArray labels = a["labels"] as JsonArray;
            sb.Append("    Labels: ").Append(labels == null || labels.Count == 0
                ? Faint("(none)")
                : string.Join(" ", labels.Select(l => LabelPicture(l?.ToString())))).Append("\n\n");
        }
    }

    /// <summary>A label in the page: its picture at the HUD's size when it is there, else its path.</summary>
    private static string LabelPicture(string path) =>
        !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path) ? $"[img=44x44]{path}[/img]" : Esc(path ?? "");

    private static string Unlock(string unlock)
    {
        if (unlock == "always") return "always";
        var (_, found, value, key) = DictionaryNumbers.ResolveReference(unlock);
        return found ? "foe level " + DictionaryNumbers.Format(key, value) : unlock + " (not written yet)";
    }

    private static void Named(StringBuilder sb, string title, JsonArray rows, JsonObject tree)
    {
        sb.Append("[font_size=19][b]").Append(Esc(title)).Append("[/b][/font_size]\n");
        foreach (JsonNode row in rows)
            sb.Append("[b]").Append(Esc(row?["name"]?.ToString())).Append(":[/b] ").Append(Text(row?["description"]?.ToString(), tree)).Append('\n');
        sb.Append('\n');
    }

    private static void Para(StringBuilder sb, string title, JsonNode node, JsonObject tree)
    {
        if (node is not JsonValue value) return;
        if (title != null) sb.Append("[b]").Append(Esc(title)).Append("[/b]\n");
        sb.Append(Text(value.ToString(), tree)).Append("\n\n");
    }

    private string FieldValue(string key, JsonNode node, JsonObject tree)
    {
        if (!References.TryGetValue(key, out string kind)) return Value(node, tree);
        return node switch
        {
            null => Faint("none"),
            JsonValue v when v.GetValueKind() == JsonValueKind.String => Reference(kind, v.ToString()),
            JsonArray list when list.Count > 0 => string.Join(", ", list.Select(item => Reference(kind, item?.ToString()))),
            _ => Value(node, tree),
        };
    }

    private string Reference(string kind, string id)
    {
        if (string.IsNullOrEmpty(id)) return Faint("not written yet");
        DictionaryEntry target = _book.Find(kind, id);
        if (target == null) return Esc(id);
        JsonArray alt = target.Array("altNames");
        string also = alt != null && alt.Count > 0 ? " (also " + string.Join(", ", alt.Select(a => a?.ToString())) + ")" : "";
        return Esc(target.Name + also) + Faint($" [{id}]");
    }

    private static string Value(JsonNode node, JsonObject tree) => node switch
    {
        null => Faint("none"),
        JsonArray array => array.Count == 0 ? Faint("none") : Esc(string.Join(", ", array.Select(v => v is JsonValue ? v.ToString() : v?.ToJsonString()))),
        JsonObject obj => string.Join("; ", obj.Select(p => $"{Esc(p.Key)}: {Value(p.Value, tree)}")),
        JsonValue value when value.GetValueKind() == JsonValueKind.String => Text(value.ToString(), tree),
        _ => Esc(node.ToJsonString()),
    };

    /// <summary>Prose with its placeholders filled; one that resolves to nothing shows as written, flagged.</summary>
    private static string Text(string text, JsonObject tree)
    {
        if (string.IsNullOrEmpty(text)) return Faint("not written yet");   // the law's empty text, said plainly
        var missing = new List<string>();
        string filled = Esc(DictionaryNumbers.Fill(text, tree, missing));
        foreach (string path in missing.Distinct()) filled = filled.Replace("{" + path + "}", "[color=#e8a33c]{" + path + "}[/color]");
        return filled;
    }

    private static string NumbersNote(NumbersResult numbers) =>
        numbers.Problem != null ? $" (error: {numbers.Problem})"
        : numbers.Missing ? " (the numeric file is not written yet)"
        : "";

    private static string SlotName(string slot) => slot switch
    {
        "ba" => "Basic attack",
        "skill1" => "Shift",
        "skill2" => "E",
        "ult" => "Ultimate",
        "arrival" => "Arrival",
        "passive" => "Passive",
        "signature" => "Signature",
        "phase" => "Phase move",
        "aggro" => "Aggro",
        "sightImproved" => "Improved sight",
        _ => slot,
    };

    private static string Status(string status) => status switch
    {
        "inGame" => "in the game",
        "prototype" => "prototype (a first pass)",
        "designed" => "designed, not in the game yet",
        "planned" => "not designed yet",
        _ => status ?? "no status",
    };

    private static string Title(string camel)
    {
        var sb = new StringBuilder();
        foreach (char c in camel)
        {
            if (char.IsUpper(c) && sb.Length > 0) sb.Append(' ');
            sb.Append(sb.Length == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static string Faint(string text) => "[color=#9a9a9a]" + Esc(text) + "[/color]";

    /// <summary>Text shown as written: a bracket would open a BBCode tag.</summary>
    private static string Esc(string text) => (text ?? "").Replace("[", "[lb]");

    // ── The numbers ───────────────────────────────────────────────────────────────────────

    private static void FillNumbers(Tree view, DictionaryEntry entry, NumbersResult numbers)
    {
        view.Clear();
        TreeItem root = view.CreateItem();
        if (numbers.Tree == null)
        {
            TreeItem note = view.CreateItem(root);
            note.SetText(0, numbers.Kind == NumbersSourceKind.None ? "No numbers for this entry."
                : numbers.Problem ?? $"{entry.NumbersSource}: the numeric file is not written yet.");
            return;
        }
        AddChildren(view, root, numbers.Tree, 0);
    }

    private static void AddChildren(Tree view, TreeItem parent, JsonNode node, int depth)
    {
        IEnumerable<(string Key, JsonNode Value)> children = node switch
        {
            // A boss's own block first: its bulk and poise are what a reader looks for, and the merged body
            // under it is the shared fighter's.
            JsonObject obj => obj.Select(p => (p.Key, p.Value)).OrderBy(p => depth == 0 && p.Key == "boss" ? 0 : 1),
            JsonArray array => array.Select((v, i) => (i.ToString(), v)),
            _ => Enumerable.Empty<(string, JsonNode)>(),
        };
        foreach ((string key, JsonNode value) in children)
        {
            TreeItem item = view.CreateItem(parent);
            item.SetText(0, key);
            bool scalarArray = value is JsonArray a && a.All(v => v is JsonValue or null);
            if (value is JsonObject || (value is JsonArray && !scalarArray))
            {
                AddChildren(view, item, value, depth + 1);
                item.Collapsed = depth >= 2;
            }
            else
            {
                item.SetText(1, DictionaryNumbers.Format(ParentKeyFor(key, parent), value));
            }
        }
    }

    // An array's elements are formatted with the array's own key (its unit), not their index.
    private static string ParentKeyFor(string key, TreeItem parent) =>
        int.TryParse(key, out _) && parent != null ? parent.GetText(0) : key;
}
