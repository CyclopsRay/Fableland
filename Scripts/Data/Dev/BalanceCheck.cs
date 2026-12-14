using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Fableland.Data;
using Fableland.Debug;

namespace Fableland.DataDev;

/// <summary>
/// The numeric files' check (T60 §7), headless:
/// <code>Godot --headless --path . res://Scenes/Data/BalanceCheck.tscn [-- --lint-lines]</code>
/// <list type="bullet">
/// <item>the loader's own rules, on files it is handed in memory (notes, merging, strictness, errors);</item>
/// <item>every registry row's file exists, loads through its type, has the row's id and kind, obeys
/// the suffix rules (<see cref="BalanceRules"/>) and its type's <c>Validate()</c>;</item>
/// <item>every file under <c>Data/Balance</c> is named by a row (none unused);</item>
/// <item>each protagonist's and foe's class reads the file its row names;</item>
/// <item>one line per identity: path, chain, key count and the values a tuner most wants;</item>
/// <item>a lint listing the numeric <c>const</c>s and <c>[Export]</c>s left in the kit, foe and boss
/// folders, per file (every line with <c>--lint-lines</c>). It never fails: presentation stays in code.</item>
/// </list>
/// Exit 0 = clean. It reads the project's files only and writes nothing.
/// </summary>
public partial class BalanceCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private int _files;

    public override void _Ready()
    {
        try
        {
            LoaderRules();
            Registry();
            NoUnusedFiles();
            ClassesReadTheirFiles();
            Lint(Array.IndexOf(OS.GetCmdlineUserArgs(), "--lint-lines") >= 0);
        }
        catch (Exception e)
        {
            _problems.Add("balance check threw: " + e);
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"BalanceCheck: OK ({_checks} checks, {_files} files)"
            : $"BalanceCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string problem)
    {
        _checks++;
        if (!ok) _problems.Add(problem);
    }

    // ── The loader's own rules, on files handed to it in memory ─────────────────────────────

    private const string Body = """
        "body": { "hp": 100, "lives": 3, "moveSpeedMps": 10, "maxJumps": 2, "jumpCooldownSec": 0.3,
          "coyoteTimeSec": 0.2, "jumpTapHeightShare": 0.6, "lipToleranceM": 0.125,
          "ceilingCornerToleranceM": 0.2, "groundAccelMps2": 100, "airAccelMps2": 59.375, "groundFrictionMps2": 93.75,
          "airFrictionMps2": 21.875, "externalDampingMps2": 28.125, "ultChargeMax": 1500,
          "ultChargePerDamageDealt": 1, "ultChargePerDamageTaken": 2 }
        """;

    private const string Magazine = """
        "magazine": { "capacity": 3, "reloadSize": 3, "reloadDelaySec": 0.75, "repeatReloadWhileMissing": false,
          "baseAttackIntervalSec": 0.25, "respawnMode": "full" }
        """;

    private void LoaderRules()
    {
        var files = new Dictionary<string, string>
        {
            ["T/Base"] = """{ "_about": "a note", "id": "Base", "kind": "shared", "body": { "hp": 1, "list": [1, 2], "inner": { "a": 1, "b": 2 } }, "rows": [ { "_n": 1, "v": 1 } ] }""",
            ["T/Child"] = """{ "id": "Child", "kind": "test", "basedOn": "T/Base", "body": { "hp": 5, "list": [3], "inner": { "b": 7, "_note": "n" } } }""",
            ["T/NoId"] = """{ "basedOn": "T/Base" }""",
            ["T/CycleA"] = """{ "id": "A", "kind": "t", "basedOn": "T/CycleB" }""",
            ["T/CycleB"] = """{ "id": "B", "kind": "t", "basedOn": "T/CycleA" }""",
            ["T/D1"] = """{ "id": "D1", "kind": "t", "basedOn": "T/D2" }""",
            ["T/D2"] = """{ "id": "D2", "kind": "t", "basedOn": "T/D3" }""",
            ["T/D3"] = """{ "id": "D3", "kind": "t", "basedOn": "T/D4" }""",
            ["T/D4"] = """{ "id": "D4", "kind": "t" }""",
            ["T/Null"] = """{ "id": "N", "kind": "t", "body": null }""",
            ["T/Comment"] = "{ \"id\": \"C\", // a comment\n \"kind\": \"t\" }",
            ["T/Trailing"] = """{ "id": "C", "kind": "t", }""",
            ["T/Duplicate"] = """{ "id": "C", "kind": "t", "body": { "hp": 1, "hp": 2 } }""",
            ["T/Typed"] = $$"""{ "id": "T", "kind": "t", {{Body}}, {{Magazine}} }""",
            ["T/Unknown"] = $$"""{ "id": "T", "kind": "t", {{Body.Replace("\"lives\": 3", "\"lives\": 3, \"livez\": 3")}}, {{Magazine}} }""",
            ["T/Missing"] = $$"""{ "id": "T", "kind": "t", {{Body.Replace("\"hp\": 100, ", "")}}, {{Magazine}} }""",
            ["T/WrongType"] = $$"""{ "id": "T", "kind": "t", {{Body.Replace("\"maxJumps\": 2", "\"maxJumps\": 1.5")}}, {{Magazine}} }""",
            ["T/NumberEnum"] = $$"""{ "id": "T", "kind": "t", {{Body}}, {{Magazine.Replace("\"full\"", "0")}} }""",
            ["T/Patched"] = """{ "id": "P", "kind": "t", "basedOn": "T/Typed", "body": { "hp": 7 } }""",
        };
        Func<string, string> real = Balance.ReadText;
        Balance.ReadText = file =>
        {
            string path = file.StartsWith(Balance.Root, StringComparison.Ordinal) && file.EndsWith(".json", StringComparison.Ordinal)
                ? file[Balance.Root.Length..^5] : file;
            return files.TryGetValue(path, out string text) ? text : null;
        };
        Balance.Forget();
        try
        {
            JsonObject child = Balance.Raw("T/Child");
            Expect(Num(child, "body", "hp") == 5, "loader: a number in the child must replace its base's");
            Expect(child["body"]?["list"] is JsonArray { Count: 1 }, "loader: an array must replace, not merge");
            Expect(Num(child, "body", "inner", "a") == 1 && Num(child, "body", "inner", "b") == 7, "loader: objects must merge key by key");
            Expect(child["body"]?["inner"] is JsonObject inner && !inner.ContainsKey("_note") && !child.ContainsKey("_about"),
                "loader: `_` notes must be stripped at any depth");
            Expect(child["rows"]?[0] is JsonObject row && !row.ContainsKey("_n"), "loader: `_` notes inside an array's objects must be stripped");
            Expect(child["id"]?.GetValue<string>() == "Child" && child["kind"]?.GetValue<string>() == "test" && !child.ContainsKey("basedOn"),
                "loader: id and kind are the child's, and basedOn never reaches a reader");
            JsonObject noId = Balance.Raw("T/NoId");
            Expect(!noId.ContainsKey("id") && !noId.ContainsKey("kind"), "loader: id and kind must never be inherited");
            Fails(() => Balance.Raw("T/CycleA"), "a basedOn cycle", "T/CycleA", "cycle");
            Fails(() => Balance.Raw("T/D1"), "a chain of four files", "T/D1", "basedOn");
            Fails(() => Balance.Raw("T/Null"), "a null", "T/Null.json", "body", "null");
            Fails(() => Balance.Raw("T/Comment"), "a comment", "T/Comment.json");
            Fails(() => Balance.Raw("T/Trailing"), "a trailing comma", "T/Trailing.json");
            Fails(() => Balance.Raw("T/Duplicate"), "a key written twice", "T/Duplicate.json");
            Fails(() => Balance.Raw("T/Nowhere"), "a missing file", "T/Nowhere.json", "no such file");

            FighterNumbers typed = Balance.Load<FighterNumbers>("T/Typed");
            Expect(typed.Body.Hp == 100f && typed.Magazine.RespawnMode == AmmoRespawnMode.Full, "loader: a whole file must read through its type");
            Expect(ReferenceEquals(typed, Balance.Load<FighterNumbers>("T/Typed")), "loader: a file must be read once and cached");
            Expect(Balance.Section<MagazineNumbers>("T/Typed", "magazine").Capacity == 3, "loader: a section must read through its type");
            Expect(Balance.Load<FighterNumbers>("T/Patched").Body.Hp == 7f && Balance.Load<FighterNumbers>("T/Patched").Body.Lives == 3,
                "loader: a typed read must see the merged file");
            Fails(() => Balance.Load<FighterNumbers>("T/Unknown"), "an unknown key", "T/Unknown.json", "livez");
            Fails(() => Balance.Load<FighterNumbers>("T/Missing"), "a missing key", "T/Missing.json", "hp");
            Fails(() => Balance.Load<FighterNumbers>("T/WrongType"), "10.5 into an int", "T/WrongType.json", "body.maxJumps");
            Fails(() => Balance.Load<FighterNumbers>("T/NumberEnum"), "an enum written as a number", "T/NumberEnum.json", "magazine.respawnMode");
            Fails(() => Balance.Section<MagazineNumbers>("T/Typed", "nope"), "a missing section", "T/Typed.json", "nope");
            Balance.Forget();
            Expect(!ReferenceEquals(typed, Balance.Load<FighterNumbers>("T/Typed")), "loader: Forget must make the next read re-read");
        }
        finally
        {
            Balance.ReadText = real;
            Balance.Forget();
        }
    }

    private void Fails(Action read, string what, params string[] mustName)
    {
        _checks++;
        try
        {
            read();
            _problems.Add($"loader: {what} must fail, and it read");
        }
        catch (BalanceException e)
        {
            foreach (string name in mustName)
                if (!e.Message.Contains(name, StringComparison.Ordinal))
                    _problems.Add($"loader: {what}: the error must name '{name}': {e.Message}");
        }
        catch (Exception e)
        {
            _problems.Add($"loader: {what} threw {e.GetType().Name}, not a BalanceException: {e.Message}");
        }
    }

    // ── The real files ────────────────────────────────────────────────────────────────────────

    private void Registry()
    {
        var ids = new HashSet<string>();
        foreach (BalanceEntry entry in BalanceRegistry.All)
        {
            string file = Balance.FileOf(entry.Path);
            Expect(ids.Add(entry.Path), $"{file}: two registry rows name it");
            Expect(Balance.Exists(entry.Path), $"{entry.Kind} {entry.Id}: no file {file}");
            object numbers;
            try
            {
                numbers = BalanceRegistry.Load(entry);
            }
            catch (BalanceException e)
            {
                _problems.Add(e.Message);
                continue;
            }
            _files++;
            JsonObject raw = Balance.Raw(entry.Path);
            Expect(raw["id"]?.GetValue<string>() == entry.Id, $"{file}: its id must be the registry's \"{entry.Id}\"");
            Expect(raw["kind"]?.GetValue<string>() == entry.Kind, $"{file}: its kind must be \"{entry.Kind}\"");
            foreach (string problem in BalanceRules.Problems(raw)) Expect(false, $"{file}: {problem}");
            if (numbers is IValidated validated)
                foreach (string problem in validated.Validate()) Expect(false, $"{file}: {problem}");
            GD.Print(Summary(entry, raw));
        }
        Expect(BalanceRegistry.All.Count >= 23, "registry: the shared files, five protagonists, two foes, thirteen bosses and the boss crab at least");
    }

    private void NoUnusedFiles()
    {
        var named = new HashSet<string>();
        foreach (BalanceEntry entry in BalanceRegistry.All) named.Add(entry.Path);
        int found = 0;
        foreach (string path in FilesUnder("res://Data/Balance", ""))
        {
            found++;
            Expect(named.Contains(path), $"{Balance.FileOf(path)}: no registry row names it (every file is used, T60 §7)");
        }
        Expect(found > 0, "res://Data/Balance holds no files");
    }

    private void ClassesReadTheirFiles()
    {
        foreach ((string id, string scenePath) in ProtagonistRoster.Entries)
        {
            ProtagonistNumbersRow row = CharacterTable.RowOf(id);
            Expect(row != null, $"protagonist {id}: the roster has it and CharacterTable names no file for it");
            if (row == null) continue;
            Node body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate();
            Expect(body.GetType().Name == row.KitClass, $"protagonist {id}: its scene's class is {body.GetType().Name}, the row says {row.KitClass}");
            string path = NumbersPathOf(body, typeof(CharacterController));
            Expect(path == row.NumbersPath, $"protagonist {id}: its kit reads '{path}', the row names '{row.NumbersPath}'");
            body.Free();
        }
        Expect(CharacterTable.Protagonists.Count == ProtagonistRoster.Entries.Length, "CharacterTable must name one file per roster protagonist");
        foreach (BossDef row in BossTable.All)
        {
            Node boss = ResourceLoader.Load<PackedScene>(row.ScenePath).Instantiate();
            // A kit of its own reads its row's file; the stand-ins field Boss PumpKing's scene,
            // whose kit file is the pumpking session's (its body plays Shared/Fighter until then).
            if (boss is Fableland.Bosses.Zone6BossFighter)
            {
                string path = NumbersPathOf(boss, typeof(CharacterController));
                Expect(path == row.NumbersPath, $"boss {row.Id}: its kit reads '{path}', the row names '{row.NumbersPath}'");
                Expect(row.NumbersType != typeof(BossNumbers), $"boss {row.Id}: a kit of its own reads its file as a fighter's, not as BossNumbers");
            }
            boss.Free();
        }
        var foeShaped = new List<FoeNumbersRow>(BalanceRegistry.Foes);
        foeShaped.AddRange(BalanceRegistry.FoeBosses);
        foreach (FoeNumbersRow row in foeShaped)
        {
            Node foe = ResourceLoader.Load<PackedScene>(row.ScenePath).Instantiate();
            Expect(foe.GetType().Name == row.FoeClass, $"foe {row.Id}: its scene's class is {foe.GetType().Name}, the row says {row.FoeClass}");
            string path = NumbersPathOf(foe, typeof(BaseFoe));
            Expect(path == row.NumbersPath, $"foe {row.Id}: its class reads '{path}', the row names '{row.NumbersPath}'");
            foe.Free();
        }
        // The map's obstacles (KingdomOfHorror.gdd §5): built by code, each class reads its row's file.
        foreach (Node obstacle in new Node[] { new Fableland.Obstacles.HauntedVine(), new Fableland.Obstacles.HauntedTree(),
                     new Fableland.Obstacles.HauntedBush(), new Fableland.Obstacles.HauntedBriar(), new Fableland.Obstacles.HauntedGreatVine() })
        {
            string path = NumbersPathOf(obstacle, typeof(Fableland.Obstacles.HauntedObstacle));
            Expect(BalanceRegistry.Obstacles.Any(row => row.Path == path && row.Id == obstacle.GetType().Name),
                $"obstacle {obstacle.GetType().Name}: its class reads '{path}', which no obstacle row of that id names");
            obstacle.Free();
        }
        // The haunted vine's family (§5.2a): a length is one plant, so the four files' lengths tile.
        foreach (string problem in HauntedVineFamily.Validate()) Expect(false, "the haunted vine's family: " + problem);
        Expect(HauntedVineFamily.Plants.All(plant => BalanceRegistry.Obstacles.Any(row => row.Path == plant.NumbersPath && row.Id == plant.Id)),
            "the haunted vine's family: every plant's file is an obstacle row of its id");
        // The map's mechanism (§5.7): a behaviour, not a body; it names its file as a constant.
        Expect(BalanceRegistry.Obstacles.Any(row => row.Path == Fableland.MapCreation.Runtime.LavaDragonBehaviour.NumbersPath && row.Id == "LavaDragon"),
            $"mechanism LavaDragon: its behaviour reads '{Fableland.MapCreation.Runtime.LavaDragonBehaviour.NumbersPath}', which no obstacle row of that id names");
        // The lava machines (§5.8): one behaviour, a file each, named by the kind's `numbers`.
        foreach (Fableland.MapCreation.Data.ObjectKind kind in Fableland.MapCreation.Data.ObjectKindRegistry.FileKinds)
        {
            if (kind.Behaviours == null) continue;
            foreach (Fableland.MapCreation.Data.BehaviourDef def in kind.Behaviours)
            {
                if (def?.Type != Fableland.MapCreation.Runtime.LavaTrapBehaviour.Type) continue;
                string id = def.Text("numbers");
                string path = string.IsNullOrEmpty(id) ? null : LavaTrapNumbers.PathOf(id);
                Expect(path != null && BalanceRegistry.Obstacles.Any(row => row.Path == path && row.Type == typeof(LavaTrapNumbers)),
                    $"mechanism {kind.Id}: its lavaTrap names the numbers '{id ?? "(none)"}', which no obstacle row of LavaTrapNumbers covers");
            }
        }
    }

    private static string NumbersPathOf(Node node, Type declaring) =>
        declaring.GetProperty("NumbersPath", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(node) as string;

    private static IEnumerable<string> FilesUnder(string dir, string prefix)
    {
        using DirAccess access = DirAccess.Open(dir);
        if (access == null) yield break;
        foreach (string file in access.GetFiles())
            if (file.EndsWith(".json", StringComparison.Ordinal)) yield return prefix + file[..^5];
        foreach (string sub in access.GetDirectories())
            foreach (string path in FilesUnder($"{dir}/{sub}", $"{prefix}{sub}/")) yield return path;
    }

    /// <summary>One line per identity: what a tuner looks for first.</summary>
    private static string Summary(BalanceEntry entry, JsonObject raw)
    {
        var parts = new List<string>();
        if (raw["body"] is JsonObject body)
        {
            if (body["hp"] != null) parts.Add($"hp {Show(body["hp"])}");
            if (body["damage"] != null) parts.Add($"damage {Show(body["damage"])}");
            if (body["moveSpeedMps"] != null) parts.Add($"{Show(body["moveSpeedMps"])} m/s");
            if (body["maxJumps"] != null) parts.Add($"{Show(body["maxJumps"])} jump(s)");
            if (entry.Kind == "shared" && body["lives"] != null) parts.Add($"{Show(body["lives"])} lives, ult {Show(body["ultChargeMax"])}");
        }
        if (raw["boss"] is JsonObject boss && boss.ContainsKey("baseHp"))
            parts.Add($"boss {Show(boss["baseHp"])} HP · damage ×{Show(boss["damageScale"])} · poise {Show(boss["knockbackTaken"])}/{Show(boss["stunTaken"])}");
        else if (raw["boss"] is JsonObject enlarged)
            parts.Add($"boss HP ×{Show(enlarged["hpMult"])} · size ×{Show(enlarged["sizeMult"])}");
        if (raw["magazine"] is JsonObject magazine)
            parts.Add($"magazine {Show(magazine["capacity"])} (+{Show(magazine["reloadSize"])} per {Show(magazine["reloadDelaySec"])} s)");
        if (raw["levels"] is JsonArray levels && raw["unlocks"] is JsonObject unlocks)
            parts.Add($"{levels.Count} levels, unlocks aggro {Show(unlocks["aggro"])} · sight {Show(unlocks["improvedSight"])} · skill1 {Show(unlocks["skill1"])} · skill2 {Show(unlocks["skill2"])}, evolves after {Show(raw["evolution"]?["afterSec"])} s");
        if (raw["toxic"] is JsonObject toxic)
            parts.Add($"toxic: at most {Show(toxic["maxStack"])} stacks · deals {Show(toxic["dealtPenaltyShare"])} less");
        if (raw["ship"] is JsonObject ship)
            parts.Add($"ship: chest {Show(ship["chestPicks"])} of {Show(ship["chestChoices"])} from {(ship["chestPool"] as JsonArray)?.Count ?? 0} · {Show(ship["freeEnchants"])} free enchantment(s)"
                      + $" · {Show(ship["sharpens"])} sharpening(s){(ship["sharpenTakesTheDay"]?.GetValue<bool>() == true ? " for the day" : " for nothing")}");
        if (raw["blessing"] is JsonObject blessing)
            parts.Add($"blessing: asks {Show(blessing["staminaNeeded"])} stamina · {Show(blessing["fireSpirits"])} fire spirits of {Show(blessing["fireSpiritHealShare"])}, 1 max HP per {Show(blessing["fireSpiritExcessPerMaxHp"])} past full · sharpen +{Show(blessing["sharpenAtk"])} ATK / +{Show(blessing["sharpenDef"])} DEF");
        if (raw["hub"] is JsonObject hub)
            parts.Add($"hub: a chest in {Show(hub["chestShare"])} of them");
        if (raw["bosses"] is JsonObject bosses)
            parts.Add($"bosses: aggression {Show(bosses["aggression"])}");
        if (raw["dial"] is JsonArray dial && raw["nodeLevel"] is JsonObject nodeLevel)
            parts.Add($"boss aggression: node +{Show(nodeLevel["realm"])}/{Show(nodeLevel["zone6Gate"])}/{Show(nodeLevel["zone6Core"])}, day +{Show(raw["dayByFoeLevel"])}, a dial of {dial.Count} rows");
        if (raw["boss"] is JsonObject scaled && scaled["aggressionScale"] != null && Math.Abs(scaled["aggressionScale"]!.GetValue<double>() - 1.0) > 1e-9)
            parts.Add($"aggression ×{Show(scaled["aggressionScale"])}");
        foreach (string section in new[] { "ba", "skill1", "skill2", "ult", "arrival", "passive", "sight" })
            if (raw.ContainsKey(section)) parts.Add(section);
        string chain = ChainOf(entry.Path);
        return $"balance  {entry.Path,-28} {entry.Kind,-11} {BalanceRules.CountLeaves(raw),3} keys  {chain}{string.Join(" · ", parts)}";
    }

    /// <summary>"← Shared/Fighter  " for a file with a basedOn chain.</summary>
    private static string ChainOf(string path)
    {
        var chain = new List<string>();
        string at = path;
        for (int i = 0; i < Balance.MaxChain; i++)
        {
            string text = Balance.ReadText(Balance.FileOf(at));
            if (text == null || JsonNode.Parse(text) is not JsonObject obj || obj["basedOn"] is not JsonValue parent) break;
            at = parent.GetValue<string>();
            chain.Add(at);
        }
        return chain.Count == 0 ? "" : "← " + string.Join(" ← ", chain) + "  ";
    }

    private static double Num(JsonObject tree, params string[] keys)
    {
        JsonNode node = tree;
        foreach (string key in keys) node = node?[key];
        return node is JsonValue value ? value.GetValue<double>() : double.NaN;
    }

    private static string Show(JsonNode node) => node switch
    {
        null => "?",
        JsonValue value when value.TryGetValue(out double d) => d.ToString("0.####", CultureInfo.InvariantCulture),
        _ => node.ToJsonString(),
    };

    // ── The lint: numbers left in the kit, foe and boss folders ─────────────────────────────────

    private static readonly Regex NumericConst = new(
        @"\b(const|static\s+readonly)\s+(float|int|double)\s+\w+\s*=", RegexOptions.Compiled);
    private static readonly Regex NumericExport = new(
        @"\[Export\]\s*(public\s+)?(float|int|double|Vector2)\s+\w+", RegexOptions.Compiled);

    private void Lint(bool everyLine)
    {
        int consts = 0, exports = 0, files = 0;
        foreach (string folder in new[] { "res://Scripts/Protagonists", "res://Scripts/Foes", "res://Scripts/Bosses", "res://Scripts/Obstacles" })
        {
            foreach (string script in ScriptsUnder(folder))
            {
                string text = ResText.Read(script);
                if (text == null) continue;
                string[] lines = text.Split('\n');
                var hits = new List<string>();
                int c = 0, e = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("//", StringComparison.Ordinal)) continue;
                    bool isConst = NumericConst.IsMatch(line), isExport = NumericExport.IsMatch(line);
                    if (!isConst && !isExport) continue;
                    if (isConst) c++; else e++;
                    hits.Add($"lint      {script["res://".Length..]}:{i + 1}  {line}");
                }
                if (hits.Count == 0) continue;
                files++;
                consts += c;
                exports += e;
                GD.Print($"lint  {script["res://".Length..],-62} {c,3} const  {e,3} export");
                if (everyLine) foreach (string hit in hits) GD.Print(hit);
            }
        }
        GD.Print($"lint: {consts} numeric const(s) and {exports} numeric [Export](s) left in {files} file(s) of the kit, foe and boss folders "
                 + "(listed for review, never a failure: presentation and engineering numbers stay in code; `-- --lint-lines` lists each)");
    }

    private static IEnumerable<string> ScriptsUnder(string dir)
    {
        using DirAccess access = DirAccess.Open(dir);
        if (access == null) yield break;
        var files = new List<string>(access.GetFiles());
        files.Sort(StringComparer.Ordinal);
        foreach (string file in files)
            if (file.EndsWith(".cs", StringComparison.Ordinal)) yield return $"{dir}/{file}";
        var dirs = new List<string>(access.GetDirectories());
        dirs.Sort(StringComparer.Ordinal);
        foreach (string sub in dirs)
        {
            if (sub == "Dev") continue;   // checks and probes, not the game
            foreach (string path in ScriptsUnder($"{dir}/{sub}")) yield return path;
        }
    }
}
