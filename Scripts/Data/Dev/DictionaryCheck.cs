namespace Fableland.Data.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fableland.Data.DictionaryData;
using Fableland.Items;
using Fableland.Map;
using Godot;

/// <summary>
/// Headless check of the dictionary (Docs/Dictionary.gdd §6, T60 §7, 40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Data/DictionaryCheck.tscn                       # exit 0 = clean
///     Godot --headless --path . res://Scenes/Data/DictionaryCheck.tscn -- --export /abs/dir   # + dictionary.json
///
/// 1. Coverage: every identity in the registries has an entry, and every entry has an identity —
///    the roster, <c>BossTable</c>, the foe roster (each foe's scene asked for its id), <c>ItemCatalog</c>,
///    <c>WorldDef.Pool</c>, the zone-6 variants and the sub-realms — under the registry's own name.
/// 2. Each entry: its required fields, each kind's own (T60 §5); a protagonist's abilities cover ba,
///    skill1, skill2, ult and arrival, each with a <c>labels</c> array and an input the InputMap knows; the
///    facts it repeats from a registry agree with it (a home realm, a boss's role, an item's tags, a world's
///    colour); its links, art paths, numbers source and every placeholder resolve.
/// 3. The viewer: the title screen's dictionary icon opens it with five tabs and every entry listed, and
///    Esc closes it.
///
/// A numeric file that does not exist yet is a WARNING until v0.16 closes (<see cref="MissingNumbersAreErrorsFor"/>,
/// the lead's switch); so is a section or a reference inside one, and a digit in prose (a typed number).
/// <c>--export &lt;dir&gt;</c> writes the whole dictionary, words and numbers resolved, to
/// <c>&lt;dir&gt;/dictionary.json</c> for the review page, and nowhere else. In a window,
/// <c>--shots=&lt;dir&gt;</c> also photographs the viewer. Nothing touches <c>user://</c>'s saves.
/// </summary>
public partial class DictionaryCheck : Node
{
    /// <summary>T60 §7: the kinds whose numbers must exist. A missing numeric file, section, reference or
    /// placeholder value is an ERROR for these and a warning for the rest. Since v0.16 phase B: the
    /// protagonists and the foes (their files are complete); the bosses join when data-core writes theirs.</summary>
    public static readonly HashSet<string> MissingNumbersAreErrorsFor = new(StringComparer.Ordinal) { "protagonist", "foe", "boss" };

    /// <summary>Entries whose numeric file exists but whose ability sections are still being written: a missing
    /// section stays a warning for them. Boss PumpKing's kit sections arrive with the pumpking session's step 2
    /// (<c>basedOn</c> the protagonist, a patch and a <c>brain</c>); remove the id when they land.</summary>
    public static readonly HashSet<string> PendingSectionsFor = new(StringComparer.Ordinal) { };  // v0.16.9: Boss PumpKing's file is whole; nothing is pending

    private static readonly string[] Statuses = { "inGame", "prototype", "designed" };
    private static readonly string[] AbilityStatuses = { "", "inGame", "prototype", "designed", "planned" };   // "": as its entry
    private static readonly string[] ProtagonistSlots = { "ba", "skill1", "skill2", "ult", "arrival" };
    private static readonly HashSet<string> NotProse = new(StringComparer.Ordinal)
    {
        "id", "kind", "status", "numbers", "related", "sources", "art", "unlock", "input", "slot", "labels",
        "homeRealm", "boss", "protagonist", "realm", "role", "signatureItems", "owner", "domain", "tags",
        "realmKind", "abbr", "colour", "foes", "subRealms", "miniBosses", "fieldsKitOf", "openedBy", "realms",
        "name", "altNames", "epithet",
    };
    private static readonly Regex FileNamePattern = new("^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);

    private readonly List<string> _errors = new();
    private readonly List<string> _warnings = new();
    private int _checks;
    private DictionaryBook _book;
    private readonly Dictionary<string, JsonObject> _templates = new(StringComparer.Ordinal);
    private JsonObject _ability;
    private IDataFiles _files;

    public override void _Ready() => CallDeferred(MethodName.Begin);

    private async void Begin()
    {
        string export = null, shots = null;
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--export" && i + 1 < args.Length) export = args[++i];
            else if (args[i].StartsWith("--export=", StringComparison.Ordinal)) export = args[i]["--export=".Length..];
            else if (args[i].StartsWith("--shots=", StringComparison.Ordinal)) shots = args[i]["--shots=".Length..];
        }

        try
        {
            _files = ResDataFiles.Instance;
            _book = DictionaryBook.Load(_files);
            foreach (string problem in _book.Problems) Error(problem);
            CheckCoverage();
            LoadTheLaw();
            foreach (DictionaryEntry entry in _book.Entries) CheckEntry(entry);
            await CheckViewer();
            if (export != null) Export(export.Trim('"'));
            if (shots != null) await Shots(shots.Trim('"'));
        }
        catch (Exception e)
        {
            Error("the check threw: " + e);
        }

        foreach (string w in _warnings) GD.Print("WARN  " + w);
        foreach (string e in _errors) GD.PrintErr("FAIL  " + e);
        string counts = string.Join(", ", DictionaryBook.Kinds.Select(k => $"{_book?.OfKind(k.Kind).Count ?? 0} {k.Folder.ToLowerInvariant()}"));
        GD.Print($"DictionaryCheck: {_book?.Entries.Count ?? 0} entries ({counts}); {_checks} checks, " +
                 $"{_errors.Count} errors, {_warnings.Count} warnings — {(_errors.Count == 0 ? "PASS" : "FAIL")}");
        GetTree().Quit(_errors.Count == 0 ? 0 : 1);
    }

    private void Error(string text) => _errors.Add(text);
    private void Warn(string text) => _warnings.Add(text);

    private void Expect(bool ok, string failure)
    {
        _checks++;
        if (!ok) Error(failure);
    }

    // ── 1. Coverage ───────────────────────────────────────────────────────────────────────

    private void CheckCoverage()
    {
        foreach (DictionaryKind kind in DictionaryBook.Kinds)
        {
            List<DictionaryIdentity> identities = DictionaryRegistry.Identities(kind.Kind);
            List<DictionaryEntry> entries = _book.OfKind(kind.Kind);
            foreach (DictionaryIdentity identity in identities)
            {
                List<DictionaryEntry> found = entries.Where(e => e.Id == identity.Id).ToList();
                Expect(found.Count == 1, found.Count == 0
                    ? $"{kind.Kind} '{identity.Id}' ({identity.DisplayName ?? identity.RealmKind}) has no dictionary entry in {DictionaryBook.Root}/{kind.Folder}"
                    : $"{kind.Kind} '{identity.Id}' has {found.Count} entries: {string.Join(", ", found.Select(e => e.FileName))}");
                if (found.Count == 1 && identity.DisplayName != null)
                    Expect(found[0].Name == identity.DisplayName, $"{found[0].Path}: name '{found[0].Name}' is not the registry's '{identity.DisplayName}'");
            }
            foreach (DictionaryEntry entry in entries)
                Expect(identities.Any(i => i.Id == entry.Id), $"{entry.Path}: '{entry.Id}' is no {kind.Kind} the game has");
        }

        foreach (var (id, _, scenePath) in DictionaryRegistry.Foes)
        {
            var scene = GD.Load<PackedScene>(scenePath);
            Node node = scene?.Instantiate();
            Expect(node is BaseFoe foe && foe.FeedbackId == id, $"foe roster: {scenePath} is not the foe '{id}' (FeedbackId {(node as BaseFoe)?.FeedbackId ?? "none"})");
            node?.Free();
        }
        foreach (var (id, _, type) in DictionaryRegistry.Obstacles)
        {
            Node node = System.Activator.CreateInstance(type) as Node;
            Expect(node is Fableland.Obstacles.HauntedObstacle obstacle && obstacle.FeedbackId == id,
                $"obstacles: {type.Name} is not the obstacle '{id}' (FeedbackId {(node as Fableland.Obstacles.HauntedObstacle)?.FeedbackId ?? "none"})");
            node?.Free();
        }
        foreach (var (id, _, objectKind, behaviour) in DictionaryRegistry.Mechanisms)
        {
            bool known = Fableland.MapCreation.Data.ObjectKindRegistry.TryGet(objectKind, out Fableland.MapCreation.Data.ObjectKind kind);
            Expect(known && kind.Behaviours != null && kind.Behaviours.Exists(b => b?.Type == behaviour)
                   && Fableland.MapCreation.Data.MapBehaviourTypes.IsKnown(behaviour),
                $"mechanisms: '{id}' is the map's kind {objectKind} with the behaviour {behaviour}, and the object registry has no such kind");
        }
    }

    // ── 2. Each entry ─────────────────────────────────────────────────────────────────────

    /// <summary>The law's templates (Docs/Dictionary.gdd §2): each there, readable and itself canonical.</summary>
    private void LoadTheLaw()
    {
        foreach (string name in DictionaryLaw.Templates.Values.Append(DictionaryLaw.AbilityTemplate))
        {
            string path = $"{DictionaryLaw.TemplateFolder}/{name}.json";
            JsonObject template = DictionaryLaw.LoadTemplate(_files, name);
            Expect(template != null, $"{path}: the law's template is missing or unreadable");
            if (template == null) continue;
            Expect(_files.ReadText(path) == DictionaryLaw.Canonical(template), $"{path}: the template is not in canonical form");
            _templates[name] = template;
        }
        if (_templates.TryGetValue(DictionaryLaw.AbilityTemplate, out JsonObject ability)) _ability = DictionaryLaw.AbilityShape(ability);
    }

    /// <summary>The law, an error for every kind: no key missing, none extra, every key in its template's order
    /// and of its type, and the file in canonical form.</summary>
    private void CheckLaw(DictionaryEntry e)
    {
        if (!DictionaryLaw.Templates.TryGetValue(e.Kind.Kind, out string name) || !_templates.TryGetValue(name, out JsonObject template) || _ability == null)
        {
            Error($"{e.Path}: no template to hold it to");
            return;
        }
        List<string> problems = DictionaryLaw.Problems(e.Raw, e.Text, template, _ability);
        _checks++;
        foreach (string problem in problems) Error($"{e.Path}: the law: {problem}");
    }

    private void CheckEntry(DictionaryEntry e)
    {
        CheckLaw(e);
        string at = e.Path;
        JsonObject d = e.Data;
        Expect(FileNamePattern.IsMatch(e.FileName), $"{at}: the file name is not readable PascalCase without spaces");
        Expect(d["kind"]?.ToString() == e.Kind.Kind, $"{at}: kind '{d["kind"]}' in the {e.Kind.Folder} folder");
        foreach (string key in new[] { "id", "name", "summary", "description", "status" }) RequireText(e, key);
        Expect(Statuses.Contains(e.Status), $"{at}: status '{e.Status}' is none of {string.Join(", ", Statuses)}");
        Expect(d.ContainsKey("numbers"), $"{at}: no 'numbers' (a source, or null)");
        Expect(d["sources"] is JsonArray s && s.Count > 0, $"{at}: no 'sources'");
        if (Require<JsonArray>(e, "related") is JsonArray related)
            foreach (JsonNode link in related)
                Expect(_book.FindLink(link?.ToString()) != null, $"{at}: related '{link}' names no entry");
        if (d["art"] is JsonObject art)
            foreach (KeyValuePair<string, JsonNode> pair in art)
                Expect(pair.Value == null || _files.Exists(pair.Value.ToString()), $"{at}: art '{pair.Key}' is not at {pair.Value}");
        else
            Expect(d["art"] == null, $"{at}: 'art' is not an object");

        NumbersResult numbers = DictionaryNumbers.Resolve(e.NumbersSource);
        if (numbers.Problem != null) Error($"{at}: numbers: {numbers.Problem}");
        else if (numbers.Missing) Missing(e, $"{at}: numbers: {DictionaryNumbers.BalanceRoot}/{e.NumbersSource}.json is not written yet");
        _checks++;
        CheckPlaceholders(e, numbers, d, "");
        LintProse(e, d, "");

        switch (e.Kind.Kind)
        {
            case "protagonist": CheckProtagonist(e, numbers); break;
            case "boss": CheckBoss(e, numbers); break;
            case "foe": CheckFoe(e, numbers); break;
            case "item": CheckItem(e); break;
            case "realm": CheckRealm(e); break;
        }
    }

    private void CheckProtagonist(DictionaryEntry e, NumbersResult numbers)
    {
        string at = e.Path;
        foreach (string key in new[] { "homeRealm", "role", "playstyle" }) RequireText(e, key);
        string home = WorldDef.Pool.FirstOrDefault(w => w.HomeProtagonistId == e.Id)?.Abbr;
        Expect(e.Word("homeRealm") == home, $"{at}: homeRealm '{e.Word("homeRealm")}', but the world pool makes '{home ?? "none"}' its home");
        JsonArray abilities = Require<JsonArray>(e, "abilities");
        if (abilities != null)
        {
            foreach (string slot in ProtagonistSlots)
            {
                int count = abilities.Count(a => a?["slot"]?.ToString() == slot);
                Expect(count == 1, $"{at}: {count} abilities in slot '{slot}' (one each of {string.Join(", ", ProtagonistSlots)})");
            }
            CheckAbilities(e, abilities, numbers, requireInput: true);
        }
        string boss = e.Word("boss");
        Expect(boss == null || (BossTable.TryGet(boss, out BossDef row) && row.ProtagonistId == e.Id), $"{at}: boss '{boss}' is no BossTable row of {e.Id}");
        if (Require<JsonArray>(e, "signatureItems") is JsonArray items)
            foreach (JsonNode item in items)
            {
                DictionaryEntry itemEntry = _book.Find("item", item?.ToString());
                Expect(itemEntry != null && itemEntry.Word("owner") == e.Id, $"{at}: signature item '{item}' has no entry whose owner is {e.Id}");
            }
    }

    private void CheckBoss(DictionaryEntry e, NumbersResult numbers)
    {
        string at = e.Path;
        if (!BossTable.TryGet(e.Id, out BossDef row)) return;   // coverage said so
        foreach (string key in new[] { "arena", "reward", "role", "realm" }) RequireText(e, key);
        string protagonist = string.IsNullOrWhiteSpace(row.ProtagonistId) ? null : row.ProtagonistId;
        Expect(e.Word("protagonist") == protagonist, $"{at}: protagonist '{e.Word("protagonist")}', the row's is '{protagonist}'");
        string realm = row.Role == BossRole.Realm ? row.WorldAbbr : row.Zone6Variant;
        Expect(e.Word("realm") == realm, $"{at}: realm '{e.Word("realm")}', the row's is '{realm}'");
        Expect(e.Word("role") == DictionaryRegistry.Camel(row.Role.ToString()), $"{at}: role '{e.Word("role")}', the row's is {row.Role}");
        Expect(e.Data.ContainsKey("differences"), $"{at}: no 'differences' (words, or null)");
        bool standIn = row.Id != BossTable.StandIn.Id && row.ScenePath == BossTable.StandIn.ScenePath;
        string kitOf = e.Word("fieldsKitOf");
        Expect(standIn ? kitOf == BossTable.StandIn.Id : kitOf == null,
            standIn ? $"{at}: it fields {BossTable.StandIn.Id}'s kit, so 'fieldsKitOf' must say so" : $"{at}: 'fieldsKitOf' '{kitOf}', but it has a kit of its own");
        Expect(!standIn || e.Status == "prototype", $"{at}: a boss on a stand-in kit is a prototype, not '{e.Status}'");
        CheckNamedRows(e, "phases", required: true);
        if (Require<JsonArray>(e, "abilities") is JsonArray abilities) CheckAbilities(e, abilities, numbers, requireInput: false);
    }

    private void CheckFoe(DictionaryEntry e, NumbersResult numbers)
    {
        string at = e.Path;
        RequireText(e, "behaviour");
        if (Require<JsonObject>(e, "habitat") is JsonObject habitat)
            Expect(habitat["realms"] is JsonArray realms && realms.Count > 0 && realms.All(r => WorldDef.ByAbbr(r?.ToString()) != null),
                $"{at}: habitat.realms must list pool worlds");
        if (Require<JsonObject>(e, "levels") is JsonObject levels)
            Expect(levels["description"] is JsonValue && levels.ContainsKey("numbers"), $"{at}: levels needs a description and a numbers source");
        if (Require<JsonArray>(e, "abilities") is not JsonArray abilities) return;
        CheckAbilities(e, abilities, numbers, requireInput: false);
        foreach (JsonNode node in abilities)
        {
            string unlock = node?["unlock"]?.ToString();
            string name = node?["name"]?.ToString();
            if (unlock == "always") { _checks++; continue; }
            if (unlock == null) { Error($"{at}: ability '{name}' has no 'unlock' (\"always\" or a FoeLevels reference)"); continue; }
            var (source, found, _, _) = DictionaryNumbers.ResolveReference(unlock);
            if (source.Problem != null) Error($"{at}: ability '{name}' unlock: {source.Problem}");
            else if (source.Missing) Missing(e, $"{at}: ability '{name}' unlock {unlock}: the numeric file is not written yet");
            else Expect(found, $"{at}: ability '{name}' unlock {unlock} names nothing in that file");
        }
    }

    private void CheckItem(DictionaryEntry e)
    {
        string at = e.Path;
        foreach (string key in new[] { "effect", "howToGet", "lifecycle", "domain" }) RequireText(e, key);
        if (!ItemCatalog.TryGet(e.Id, out ItemDef def)) return;
        JsonObject row = DictionaryRegistry.ItemTree(e.Id);
        Expect(e.Word("domain") == row["domain"]?.ToString(), $"{at}: domain '{e.Word("domain")}', the catalog's is '{row["domain"]}'");
        string tags = string.Join(",", (e.Array("tags") ?? new JsonArray()).Select(t => t?.ToString()).OrderBy(t => t));
        string rowTags = string.Join(",", row["tags"]!.AsArray().Select(t => t?.ToString()).OrderBy(t => t));
        Expect(tags == rowTags, $"{at}: tags [{tags}], the catalog's are [{rowTags}]");
        Expect(e.Data.ContainsKey("owner"), $"{at}: no 'owner' (a protagonist, or null)");
        string owner = e.Word("owner");
        if (owner != null)
        {
            DictionaryEntry protagonist = _book.Find("protagonist", owner);
            Expect(protagonist?.Array("signatureItems")?.Any(i => i?.ToString() == e.Id) == true, $"{at}: owner '{owner}' does not list it among its signature items");
        }
        string icon = e.Data["art"]?["icon"]?.ToString();
        Expect(icon == def.IconPath, $"{at}: art.icon '{icon}' is not the catalog's icon '{def.IconPath}'");
    }

    private void CheckRealm(DictionaryEntry e)
    {
        string at = e.Path;
        DictionaryIdentity identity = DictionaryRegistry.Identities("realm").FirstOrDefault(i => i.Id == e.Id);
        if (identity == null) return;
        foreach (string key in new[] { "artMedium", "landscape", "realmKind" }) RequireText(e, key);
        Expect(e.Word("realmKind") == identity.RealmKind, $"{at}: realmKind '{e.Word("realmKind")}', but the registries make it a {identity.RealmKind}");
        foreach (string key in new[] { "foes", "laws", "subRealms" }) Require<JsonArray>(e, key);
        foreach (JsonNode foe in e.Array("foes") ?? new JsonArray())
            Expect(DictionaryRegistry.Foes.Any(f => f.Id == foe?.ToString()), $"{at}: foe '{foe}' is no foe");
        foreach (JsonNode sub in e.Array("subRealms") ?? new JsonArray())
            Expect(RealmTable.TryGet(sub?.ToString(), out _), $"{at}: sub-realm '{sub}' is no RealmTable row");
        CheckNamedRows(e, "laws", required: false);
        string protagonist = e.Word("protagonist");
        Expect(protagonist == null || _book.Find("protagonist", protagonist) != null, $"{at}: protagonist '{protagonist}' has no entry");

        switch (identity.RealmKind)
        {
            case "world":
            {
                WorldDef world = WorldDef.ByAbbr(e.Id);
                Expect(e.Word("abbr") == world.Abbr, $"{at}: abbr '{e.Word("abbr")}'");
                ExpectColour(e, world.Color);
                Expect(protagonist == world.HomeProtagonistId, $"{at}: protagonist '{protagonist}', the world's home protagonist is '{world.HomeProtagonistId}'");
                Expect(e.Word("boss") == BossTable.ForWorld(world.Abbr)?.Id, $"{at}: boss '{e.Word("boss")}', its capital is held by '{BossTable.ForWorld(world.Abbr)?.Id}'");
                Expect(RealmLawTable.ForWorld(world.Abbr) == null || e.Array("laws")?.Count > 0, $"{at}: the world has a law (RealmLawTable) and the entry lists none");
                break;
            }
            case "zone6":
            {
                Zone6VariantDef variant = Zone6Table.Variant(e.Id);
                Expect(e.Word("abbr") == "XX", $"{at}: a zone-6 variant's abbr is XX");
                ExpectColour(e, WorldDef.VoidColor);
                Expect(e.Word("boss") == variant.FinalBossId, $"{at}: boss '{e.Word("boss")}', its final boss is '{variant.FinalBossId}'");
                string minis = string.Join(",", (e.Array("miniBosses") ?? new JsonArray()).Select(m => m?.ToString()));
                Expect(minis == string.Join(",", variant.MiniBossIds), $"{at}: miniBosses [{minis}], the variant's gates are [{string.Join(",", variant.MiniBossIds)}]");
                break;
            }
            default:
            {
                string boss = e.Word("boss");
                Expect(boss == null || BossTable.TryGet(boss, out _), $"{at}: boss '{boss}' is no BossTable row");
                break;
            }
        }
    }

    private void ExpectColour(DictionaryEntry e, Color colour)
    {
        string hex = e.Word("colour");
        bool ok = hex != null && Color.HtmlIsValid(hex);
        if (ok)
        {
            Color c = Color.FromHtml(hex);
            ok = Mathf.Abs(c.R - colour.R) <= 1.01f / 255f && Mathf.Abs(c.G - colour.G) <= 1.01f / 255f && Mathf.Abs(c.B - colour.B) <= 1.01f / 255f;
        }
        Expect(ok, $"{e.Path}: colour '{hex}' is not the registry's {DictionaryRegistry.Hex(colour)}");
    }

    /// <summary>Skill labels (the owner, 2026-12-04; Docs/Dictionary.gdd §3): a label is a picture — black,
    /// greys and transparency only, no letters (<see cref="Fableland.UI.SkillLabels.RuleProblems"/>) — that is
    /// there; a protagonist's skill 1 and skill 2 each name exactly the one the HUD shows on that slot.</summary>
    private void CheckLabels(DictionaryEntry e, JsonObject a, JsonArray labels, string at)
    {
        foreach (JsonNode node in labels)
        {
            string path = node?.ToString();
            bool there = path != null && _files.Exists(path);
            Expect(there, $"{at}: label '{path}' is not there");
            if (!there) continue;
            List<string> broken = Fableland.UI.SkillLabels.RuleProblems(_files.ReadText(path));
            Expect(broken.Count == 0, $"{at}: label '{path}' breaks the rule (black, greys, transparency, no letters): {string.Join("; ", broken)}");
        }
        string slot = a["slot"]?.ToString();
        if (e.Kind.Kind == "protagonist" && slot is "skill1" or "skill2")
        {
            string hud = Fableland.UI.SkillLabels.PathFor(e.Id, slot);
            Expect(labels.Count == 1 && labels[0]?.ToString() == hud, $"{at}: its label must be the one the HUD shows ({hud})");
        }
    }

    private void CheckAbilities(DictionaryEntry e, JsonArray abilities, NumbersResult numbers, bool requireInput)
    {
        foreach (JsonNode node in abilities)
        {
            string at = $"{e.Path}: ability '{node?["name"]}' ({node?["slot"]})";
            if (node is not JsonObject a) { Error($"{e.Path}: an ability is not an object"); continue; }
            Expect(a["slot"] is JsonValue && a["name"] is JsonValue && a["description"] is JsonValue, $"{at}: needs a slot, a name and a description");
            Expect(a["labels"] is JsonArray, $"{at}: no 'labels' array (the owner's placeholder: [])");
            if (a["labels"] is JsonArray labels) CheckLabels(e, a, labels, at);
            Expect(!requireInput || a.ContainsKey("input"), $"{at}: no 'input' (an InputMap action, or null)");
            string input = a["input"]?.ToString();
            Expect(input == null || InputMap.HasAction(input), $"{at}: input '{input}' is no InputMap action");
            string status = a["status"]?.ToString();
            Expect(status == null || AbilityStatuses.Contains(status), $"{at}: status '{status}' is none of {string.Join(", ", AbilityStatuses)}");
            string section = a["numbers"]?.ToString();
            if (section != null && numbers.Tree != null)
            {
                if (!DictionaryNumbers.TryGet(numbers.Tree, section, out _))
                {
                    if (PendingSectionsFor.Contains(e.Id)) Warn($"{at}: section '{section}' is not in {e.NumbersSource} yet (pending: its kit's sections are still being written)");
                    else Missing(e, $"{at}: section '{section}' is not in {e.NumbersSource}");
                }
                _checks++;
            }
        }
    }

    private void CheckNamedRows(DictionaryEntry e, string key, bool required)
    {
        if (e.Data[key] is not JsonArray rows) { if (required) Error($"{e.Path}: no '{key}' array"); return; }
        foreach (JsonNode row in rows)
            Expect(row?["name"] is JsonValue && row["description"] is JsonValue, $"{e.Path}: every one of '{key}' needs a name and a description");
    }

    private void CheckPlaceholders(DictionaryEntry e, NumbersResult numbers, JsonNode node, string key)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (KeyValuePair<string, JsonNode> pair in obj) CheckPlaceholders(e, numbers, pair.Value, pair.Key);
                break;
            case JsonArray array:
                foreach (JsonNode item in array) CheckPlaceholders(e, numbers, item, key);
                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                foreach (string path in DictionaryNumbers.Placeholders(value.ToString()))
                {
                    if (numbers.Tree == null)
                    {
                        if (numbers.Missing) Missing(e, $"{e.Path}: placeholder {{{path}}} waits for {e.NumbersSource}");
                        else Error($"{e.Path}: placeholder {{{path}}} has no numbers to resolve against");
                        continue;
                    }
                    Expect(DictionaryNumbers.TryGet(numbers.Tree, path, out JsonNode v) && v is JsonValue,
                        $"{e.Path}: placeholder {{{path}}} resolves to no number in {e.NumbersSource}");
                }
                break;
        }
    }

    /// <summary>A digit in prose is a typed number (T60 §5: use a placeholder): a warning, for a person to read.</summary>
    private void LintProse(DictionaryEntry e, JsonNode node, string key)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (KeyValuePair<string, JsonNode> pair in obj)
                    if (!NotProse.Contains(pair.Key)) LintProse(e, pair.Value, pair.Key);
                break;
            case JsonArray array:
                foreach (JsonNode item in array) LintProse(e, item, key);
                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                string bare = Regex.Replace(Regex.Replace(value.ToString(), @"\{[^}]*\}", ""), @"\b[Zz]one 6\b", "zone six");   // "zone 6" is a place's name, not a number
                Match digit = Regex.Match(bare, @".{0,20}\d.{0,20}");
                if (digit.Success) Warn($"{e.Path}: '{key}' types a number: “…{digit.Value}…”");
                break;
        }
    }

    private void Missing(DictionaryEntry e, string text)
    {
        if (MissingNumbersAreErrorsFor.Contains(e.Kind.Kind)) Error(text);
        else Warn(text);
    }

    private void RequireText(DictionaryEntry e, string key) =>
        Expect(!string.IsNullOrWhiteSpace(e.Word(key)), $"{e.Path}: '{key}' is empty or missing");

    private T Require<T>(DictionaryEntry e, string key) where T : JsonNode
    {
        var node = e.Data[key] as T;
        Expect(node != null, $"{e.Path}: '{key}' is missing or not a {typeof(T).Name}");
        return node;
    }

    // ── 3. The viewer, from the title screen ──────────────────────────────────────────────

    private async Task CheckViewer()
    {
        Node menu = GD.Load<PackedScene>("res://Scenes/Menu.tscn").Instantiate();
        GetTree().Root.AddChild(menu);
        await Frames(3);
        try
        {
            var icon = menu.GetNodeOrNull<Button>("Chrome/Icons/DictionaryButton");
            Expect(icon != null, "Menu.tscn has no Chrome/Icons/DictionaryButton");
            if (icon == null) return;
            icon.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(3);
            var screen = FindAll<Fableland.UI.DictionaryScreen>(menu).FirstOrDefault();
            Expect(screen != null, "the dictionary icon did not open the dictionary");
            if (screen == null) return;
            var tabs = FindAll<TabContainer>(screen).FirstOrDefault();
            Expect(tabs?.GetTabCount() == DictionaryBook.Kinds.Count, $"the dictionary shows {tabs?.GetTabCount() ?? 0} tabs, not {DictionaryBook.Kinds.Count}");
            int listed = FindAll<ItemList>(screen).Sum(list => list.ItemCount);
            Expect(listed == _book.Entries.Count, $"the dictionary lists {listed} entries of {_book.Entries.Count}");
            int words = FindAll<RichTextLabel>(screen).Count(label => label.GetParsedText().Contains("Labels:", StringComparison.Ordinal));
            Expect(words >= 2, "the protagonist and boss pages show no ability label rows");
            Expect(screen.SelectEntry("protagonist", "Pomegraknight") &&
                   FindAll<RichTextLabel>(screen).Any(l => l.Text.Contains("[img", StringComparison.Ordinal) && l.Text.Contains("UI/Labels/skill1.svg", StringComparison.Ordinal)),
                "a protagonist's page shows its skill labels as pictures");
            Expect(screen.SelectEntry("realm", "BM") && FindAll<RichTextLabel>(screen).Any(l => l.GetParsedText().Contains("1 more jump", StringComparison.Ordinal)),
                "the Banboo Maze's law did not show its placeholder filled ({law.extraJumps} → 1)");

            // v0.17: an entry's picture at the top, its icon in the list, an empty text said plainly, and Sifu
            // Pangda's home with its other names (the owner's v16-look and v16-homes).
            Expect(screen.SelectEntry("protagonist", "Pomegraknight") && FindAll<TextureRect>(screen).Any(r => r.Visible && r.Texture != null),
                "a protagonist's page shows its picture");
            Expect(FindAll<ItemList>(screen).Any(list => Enumerable.Range(0, list.ItemCount).Any(i => list.GetItemIcon(i) != null)),
                "the lists show the entries' icons");
            Expect(screen.SelectEntry("protagonist", "Sifu Pangda") && FindAll<RichTextLabel>(screen).Any(l => l.GetParsedText().Contains("Wulin (武林), Wu Lin", StringComparison.Ordinal)),
                "Sifu Pangda's page names his home's other names, Wulin (武林) and Wu Lin");
            Expect(screen.SelectEntry("boss", "z6_weigher") && FindAll<RichTextLabel>(screen).Any(l => l.GetParsedText().Contains("not written yet", StringComparison.Ordinal)),
                "an empty text shows as \"not written yet\"");

            Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = true });
            await Frames(3);
            Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = false });
            Expect(!IsInstanceValid(screen) || screen.IsQueuedForDeletion(), "Esc did not close the dictionary");
            Expect(FindAll<Fableland.UI.DictionaryScreen>(menu).Count == 0 && menu.GetNodeOrNull("DictionaryLayer") == null,
                "the dictionary's layer outlived it");
        }
        finally
        {
            menu.QueueFree();
            await Frames(2);
        }
    }

    private static List<T> FindAll<T>(Node root) where T : Node
    {
        var found = new List<T>();
        foreach (Node child in root.GetChildren())
        {
            if (child is T t) found.Add(t);
            found.AddRange(FindAll<T>(child));
        }
        return found;
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    // ── The export (T60 §7) ───────────────────────────────────────────────────────────────

    private void Export(string dir)
    {
        string folder = Path.GetFullPath(dir);
        Directory.CreateDirectory(folder);
        var kinds = new JsonArray();
        foreach (DictionaryKind kind in DictionaryBook.Kinds)
        {
            var entries = new JsonArray();
            foreach (DictionaryEntry entry in _book.OfKind(kind.Kind, DictionaryRegistry.Order(kind.Kind))) entries.Add(Resolved(entry));
            kinds.Add(new JsonObject { ["kind"] = kind.Kind, ["title"] = kind.Title, ["entries"] = entries });
        }
        var doc = new JsonObject
        {
            ["_about"] = "The Fableland dictionary, resolved: each entry's words with its placeholders filled, and its numbers as a tree. Written by DictionaryCheck --export (Docs/Dictionary.gdd).",
            ["version"] = GameVersion.Current,
            ["kinds"] = kinds,
            ["check"] = new JsonObject
            {
                ["errors"] = new JsonArray(_errors.Select(x => (JsonNode)x).ToArray()),
                ["warnings"] = new JsonArray(_warnings.Select(x => (JsonNode)x).ToArray()),
            },
        };
        string path = Path.Combine(folder, "dictionary.json");
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(path, doc.ToJsonString(options) + "\n");
        GD.Print($"DictionaryCheck: exported {_book.Entries.Count} entries to {path}");
    }

    private static JsonObject Resolved(DictionaryEntry entry)
    {
        NumbersResult numbers = DictionaryNumbers.Resolve(entry.NumbersSource);
        var copy = (JsonObject)entry.Data.DeepClone();
        FillStrings(copy, numbers.Tree);
        copy["file"] = entry.Path;
        copy["numbersResolved"] = numbers.Tree?.DeepClone();
        copy["numbersNote"] = numbers.Problem ?? (numbers.Missing ? "the numeric file is not written yet" : null);
        if (copy["abilities"] is JsonArray abilities)
        {
            foreach (JsonObject ability in abilities.OfType<JsonObject>())
            {
                string input = ability["input"]?.ToString();
                if (input != null) ability["inputKeys"] = Fableland.UI.ControlsCard.KeysOf(input);
                string section = ability["numbers"]?.ToString();
                if (section != null && DictionaryNumbers.TryGet(numbers.Tree, section, out JsonNode sub)) ability["numbersResolved"] = sub?.DeepClone();
                string unlock = ability["unlock"]?.ToString();
                if (unlock != null && unlock != "always")
                {
                    var (_, found, value, _) = DictionaryNumbers.ResolveReference(unlock);
                    ability["unlockLevel"] = found ? value?.DeepClone() : null;
                }
            }
        }
        return copy;
    }

    private static void FillStrings(JsonNode node, JsonObject tree)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (string key in obj.Select(p => p.Key).ToList())
                {
                    if (obj[key] is JsonValue v && v.GetValueKind() == JsonValueKind.String) obj[key] = DictionaryNumbers.Fill(v.ToString(), tree);
                    else FillStrings(obj[key], tree);
                }
                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue v && v.GetValueKind() == JsonValueKind.String) array[i] = DictionaryNumbers.Fill(v.ToString(), tree);
                    else FillStrings(array[i], tree);
                }
                break;
        }
    }

    // ── Pictures of the viewer (a window only) ────────────────────────────────────────────

    private async Task Shots(string dir)
    {
        if (DisplayServer.GetName() == "headless")
        {
            Warn("--shots needs a window: no pictures taken headless");
            return;
        }
        string folder = Path.GetFullPath(dir);
        Directory.CreateDirectory(folder);
        Node menu = GD.Load<PackedScene>("res://Scenes/Menu.tscn").Instantiate();
        GetTree().Root.AddChild(menu);
        await Frames(10);
        var screen = Fableland.UI.DictionaryScreen.Open(menu);
        await Frames(5);
        foreach ((string kind, string id, string scrollTo, string name) in new (string, string, string, string)[]
                 {
                     ("protagonist", "Pomegraknight", "Shift — Blush", "01_protagonist_pomegraknight"),
                     ("boss", "z6_ferryman", null, "02_boss_ferryman"),
                     ("foe", "crab", null, "03_foe_crab"),
                     ("item", "fanchens_heart", null, "04_item_fanchens_heart"),
                     ("realm", "BM", null, "05_realm_banboo_maze"),
                 })
        {
            Expect(screen.SelectEntry(kind, id), $"shots: no entry {kind}/{id} to show");
            await Frames(4);
            if (scrollTo != null) Expect(screen.ScrollWordsTo(kind, scrollTo), $"shots: no '{scrollTo}' in {kind}/{id}");
            await Frames(8);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
        }
        menu.QueueFree();
        await Frames(2);
        GD.Print($"DictionaryCheck: pictures in {folder}");
    }
}
