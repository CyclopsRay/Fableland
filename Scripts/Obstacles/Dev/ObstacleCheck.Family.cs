namespace Fableland.Obstacles.Dev;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The haunted vine's family (KingdomOfHorror.gdd §5.2a; the owner, 2026-12-13: "生成几种高矮不同的haunted
/// vine，以及对应的动画，不要用一个翻来覆去的做"), the part of <see cref="ObstacleCheck"/> that holds it:
/// the four plants' spans tile and a vine's plant follows its length · each plant has its own
/// numbers and its own pictures, in its own files, drawn for its longest · no plant's still is
/// another's, straight or mirrored · each builds, shows its sprout, grows through its own frames in
/// its file's time to its grown still, strikes with its file's touch, is cut down, rests its file's
/// time and grows back · a body too thick for one plant is two different plants · a Vine Zone deals
/// the plants that fit each root, the same for the same seed · a map's copy is the plant its length
/// makes, whichever kind it was placed as.
/// </summary>
public partial class ObstacleCheck
{
    private const string ArtRoot = "res://Assets/Sprites/Obstacles/";
    private const string VineZoneRule = "rule.kh_vineZone";
    // Two stills whose outlines agree this much are one picture: a copy, turned over or not, agrees
    // 1.0; the four plants' stills agree 0.35 to 0.72 (measured in the same way by the art's tools).
    private const float SamePicture = 0.9f;
    private const int MaskSide = 48;

    /// <summary>The length a plant is tried at: the middle of its span.</summary>
    private static float Typical(VinePlant plant)
    {
        ObstacleBodyNumbers body = plant.Numbers.Body;
        return (body.MinLengthM + body.MaxLengthM) * 0.5f;
    }

    /// <summary>The kind a plant is placed and dealt as: <c>kh.haunted_bush</c> for <c>HauntedBush</c>.</summary>
    private static string KindOf(VinePlant plant) => "kh." + FeedbackIds.FromTypeName(plant.Id);

    private static bool SameSettings(ResolvedSpawn a, ResolvedSpawn b)
    {
        Dictionary<string, string> pa = a?.Object?.Props, pb = b?.Object?.Props;
        if (pa == null || pb == null) return pa == pb;
        return pa.Count == pb.Count && pa.All(pair => pb.TryGetValue(pair.Key, out string value) && value == pair.Value);
    }

    private static string Signature(List<ResolvedSpawn> dealt) =>
        string.Join(" | ", dealt.Select(d => $"{d.DefId}@{d.X},{d.Y}:" + (d.Object?.Props == null ? "-"
            : string.Join(",", ObstacleSpec.Keys.Select(key => d.Object.Props.TryGetValue(key, out string v) ? v : "?")))));

    // ── 14. The family: spans, lengths, numbers, pictures ───────────────────────────────

    private void ProbeFamilyData()
    {
        IReadOnlyList<VinePlant> plants = HauntedVineFamily.Plants;
        Expect(plants.Count >= 3, $"family: the haunted vine comes in several plants by height ({plants.Count})");
        var tiling = HauntedVineFamily.Validate().ToList();
        Expect(tiling.Count == 0, "family: its plants' lengths tile, smallest first (" + string.Join("; ", tiling) + ")");

        // A vine's plant follows its length: the top of a span and its middle are the plant; the line
        // between two is the smaller; outside the family's span it is the nearest end's.
        for (int i = 0; i < plants.Count; i++)
        {
            VinePlant plant = plants[i];
            ObstacleBodyNumbers body = plant.Numbers.Body;
            Expect(HauntedVineFamily.For(body.MaxLengthM).Id == plant.Id && HauntedVineFamily.For(Typical(plant)).Id == plant.Id,
                $"family: a vine {Typical(plant):0.##} m or {body.MaxLengthM:0.##} m long is the {plant.Name} (it is {HauntedVineFamily.For(Typical(plant)).Id} and {HauntedVineFamily.For(body.MaxLengthM).Id})");
            if (i > 0)
                Expect(HauntedVineFamily.For(body.MinLengthM + 0.05f).Id == plant.Id && HauntedVineFamily.For(body.MinLengthM).Id == plants[i - 1].Id,
                    $"family: just over {body.MinLengthM:0.##} m a vine is the {plant.Name}, and at {body.MinLengthM:0.##} m the smaller {plants[i - 1].Name}");
            HauntedVine made = HauntedVines.For(new ObstacleSpec { LengthM = Typical(plant), ThicknessM = 1f });
            Expect(made.GetType() == HauntedVines.ClassOf(plant) && made.GetType().Name == plant.Id && made.Plant.Id == plant.Id,
                $"family: the body of a {Typical(plant):0.##} m vine is a {plant.Id} (it is a {made.GetType().Name} of the plant {made.Plant.Id})");
            Expect(made.FeedbackId == FeedbackIds.FromTypeName(plant.Id), $"family: the {plant.Name} is its own identity ({made.FeedbackId})");
            made.Free();
        }
        HauntedVine tiny = HauntedVines.For(new ObstacleSpec { LengthM = 0.1f }), huge = HauntedVines.For(new ObstacleSpec { LengthM = 99f });
        Expect(tiny.Plant.Id == plants[0].Id && huge.Plant.Id == plants[^1].Id,
            $"family: a length outside its span is the nearest end's plant ({tiny.Plant.Id}, {huge.Plant.Id})");
        tiny.Free();
        huge.Free();
        Expect(plants.Select(HauntedVines.ClassOf).Distinct().Count() == plants.Count && plants.All(p => HauntedVines.ClassOf(p) != null),
            "family: every plant has a body class of its own");

        // Each its own specifications: its own file, and no two with the same health, touch, rest and speed.
        Expect(plants.Select(p => p.NumbersPath).Distinct().Count() == plants.Count, "family: every plant has a numeric file of its own");
        var specs = plants.Select(p => p.Numbers).Select(n => (n.Body.Hp, n.Touch.Damage, n.Body.RestSec, n.Growth.MediumMps)).ToList();
        Expect(specs.Distinct().Count() == plants.Count,
            "family: every plant has its own specifications (health, touch, rest, speed): " + string.Join(" · ", specs));

        // Its own pictures: three stills and a sheet in its own folder, drawn for its longest, the
        // growth running from its sprout through its young stage to its grown one.
        var masks = new Dictionary<string, bool[][]>();
        var files = new HashSet<string>();
        foreach (VinePlant plant in plants)
        {
            ObstacleArt art = ObstacleArt.For(plant.Id, plant.ArtStem);
            Expect(art != null, $"family: the {plant.Name} has its pictures ({ArtRoot}{plant.Id}/{plant.ArtStem}_stages.json, _grow.json, three stills, a sheet)");
            if (art == null) continue;
            string folder = ArtRoot + plant.Id + "/";
            Expect(art.StillPaths.Length == 3 && art.StillPaths.All(path => path.StartsWith(folder)) && art.SheetPath.StartsWith(folder),
                $"family: the {plant.Name}'s three stills and its growth are in its own folder ({string.Join(", ", art.StillPaths)}; {art.SheetPath})");
            foreach (string path in art.StillPaths.Append(art.SheetPath))
                Expect(files.Add(path), $"family: {path} is the picture of two plants");
            Expect(art.FullM >= plant.Numbers.Body.MaxLengthM - 0.001f,
                $"family: the {plant.Name}'s stills are drawn for {art.FullM} m and its file lets it grow to {plant.Numbers.Body.MaxLengthM} m (a still is never scaled up)");
            bool rising = true;
            for (int f = 1; f < art.Frames; f++) rising &= art.Share[f] >= art.Share[f - 1];
            Expect(rising && Mathf.Abs(art.Share[^1] - 1f) < 0.03f && art.Frames >= 16,
                $"family: the {plant.Name}'s growth only rises, to its full height, over {art.Frames} frames (it ends at {art.Share[^1]:0.00})");
            Expect(Mathf.Abs(art.Share[0] - art.StillShare[0]) < 0.06f,
                $"family: the {plant.Name}'s growth starts on its sprout ({art.Share[0]:0.00} of its height; the still is {art.StillShare[0]:0.00})");
            // (A growth's heights are held never to fall, and Rika rises a little past the young picture before
            // it settles on it: the frame the young stage rests on reads up to a tenth of the height over its still.)
            Expect(art.YoungFrame > 0 && art.YoungFrame < art.Frames - 1 && Mathf.Abs(art.Share[art.YoungFrame] - art.StillShare[1]) < 0.1f
                   && art.StillShare[0] < art.StillShare[1] && art.StillShare[1] < art.StillShare[2],
                $"family: the {plant.Name}'s growth passes through its young stage (frame {art.YoungFrame}: {art.Share[Mathf.Clamp(art.YoungFrame, 0, art.Frames - 1)]:0.00}; the stills stand {art.StillShare[0]:0.00}, {art.StillShare[1]:0.00}, {art.StillShare[2]:0.00})");
            masks[plant.Id] = art.StillPaths.Select(MaskOf).ToArray();
            Expect(masks[plant.Id].All(m => m != null), $"family: the {plant.Name}'s stills read as pictures");
        }
        Expect(masks.Count == plants.Count, $"family: all {plants.Count} plants' pictures were compared ({masks.Count})");

        // No plant is another's picture, as painted or turned over.
        float closest = 0f;
        string closestPair = "-";
        for (int i = 0; i < plants.Count; i++)
        {
            for (int j = i + 1; j < plants.Count; j++)
            {
                if (!masks.TryGetValue(plants[i].Id, out bool[][] a) || !masks.TryGetValue(plants[j].Id, out bool[][] b)) continue;
                for (int stage = 0; stage < 3; stage++)
                {
                    if (a[stage] == null || b[stage] == null) continue;
                    float straight = Alike(a[stage], b[stage], false), mirrored = Alike(a[stage], b[stage], true);
                    Expect(straight < SamePicture && mirrored < SamePicture,
                        $"family: the {plants[i].Name}'s stage {stage + 1} is the {plants[j].Name}'s picture ({straight:0.00} alike as painted, {mirrored:0.00} turned over; a different plant is under {SamePicture})");
                    if (Mathf.Max(straight, mirrored) > closest)
                    {
                        closest = Mathf.Max(straight, mirrored);
                        closestPair = $"{plants[i].ArtStem}/{plants[j].ArtStem} stage {stage + 1}";
                    }
                }
            }
        }
        GD.Print($"  obstacle family        {plants.Count} plants: " + string.Join(" · ", plants.Select(p =>
                     $"{p.Name} {p.Numbers.Body.MinLengthM:0.#}–{p.Numbers.Body.MaxLengthM:0.#} m, {p.Numbers.Body.Hp} HP, touch {p.Numbers.Touch.Damage}, rest {p.Numbers.Body.RestSec} s"))
                 + $" · no two stills alike (closest {closest:0.00}: {closestPair})");
    }

    /// <summary>A still's outline, its painted part stretched to one square: read from the picture's
    /// own file (a headless run has no renderer to ask).</summary>
    private static bool[] MaskOf(string resPath)
    {
        Image picture = Image.LoadFromFile(ProjectSettings.GlobalizePath(resPath));
        if (picture == null || picture.IsEmpty()) return null;
        int w = picture.GetWidth(), h = picture.GetHeight(), x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (picture.GetPixel(x, y).A < 0.16f) continue;
                x0 = Mathf.Min(x0, x);
                x1 = Mathf.Max(x1, x);
                y0 = Mathf.Min(y0, y);
                y1 = Mathf.Max(y1, y);
            }
        }
        if (x1 < x0 || y1 < y0) return null;
        Image painted = picture.GetRegion(new Rect2I(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        painted.Resize(MaskSide, MaskSide, Image.Interpolation.Bilinear);
        var mask = new bool[MaskSide * MaskSide];
        for (int y = 0; y < MaskSide; y++)
            for (int x = 0; x < MaskSide; x++)
                mask[y * MaskSide + x] = painted.GetPixel(x, y).A > 0.4f;
        return mask;
    }

    /// <summary>How much two outlines agree (what both cover over what either covers), the second
    /// as it is or turned over left to right.</summary>
    private static float Alike(bool[] a, bool[] b, bool mirrored)
    {
        int both = 0, either = 0;
        for (int y = 0; y < MaskSide; y++)
        {
            for (int x = 0; x < MaskSide; x++)
            {
                bool pa = a[y * MaskSide + x], pb = b[y * MaskSide + (mirrored ? MaskSide - 1 - x : x)];
                if (pa && pb) both++;
                if (pa || pb) either++;
            }
        }
        return either == 0 ? 0f : (float)both / either;
    }

    // ── 15. The family's bodies: build, grow, strike, cut, grow back ────────────────────

    private async Task ProbeFamilyBodies()
    {
        Node2D stage = Stage();
        IReadOnlyList<VinePlant> plants = HauntedVineFamily.Plants;
        int count = plants.Count;
        var bodies = new List<HauntedVine>();
        for (int i = 0; i < count; i++)
        {
            var spec = new ObstacleSpec { Direction = GrowDirection.Up, LengthM = Typical(plants[i]), ThicknessM = 1f, Speed = GrowthSpeed.Medium, Grown = false };
            bodies.Add(Place(stage, HauntedVines.For(spec), 14f * i, spec, 1, "family_" + plants[i].Id));
        }
        await Ticks(5);
        for (int i = 0; i < count; i++)
        {
            HauntedVine body = bodies[i];
            HauntedVineNumbers n = plants[i].Numbers;
            Expect(body.Plant.Id == plants[i].Id && ReferenceEquals(body.Numbers, n),
                $"family: the {plants[i].Name}'s body reads its own file ({body.Plant.NumbersPath})");
            Expect(Mathf.Abs(body.FullPx - Units.Px(Typical(plants[i]))) < 1f && Mathf.Abs(body.MaxHp - n.Body.Hp * FoeStats.ForLevel(1).HpMult) < 0.01f,
                $"family: the {plants[i].Name} is {M(body.FullPx)} m with {body.MaxHp} health; its length is {Typical(plants[i]):0.##} m and its file says {n.Body.Hp}");
            Expect(body.Art == null || body.Shown(body.Art, 0f) == (0, -1), $"family: before the fight the {plants[i].Name} is its sprout");
            IReadOnlyList<HauntedVine.PlantLook> looks = body.Looks();
            Expect(looks.Count == 1 && looks[0].Plant.Id == plants[i].Id, $"family: a {plants[i].Name} 1 m thick is drawn as one plant, its own ({looks.Count})");
        }

        // It grows in its file's time, through its own frames in order, to its grown still.
        _open = true;
        var done = new int[count];
        var last = new int[count];
        var seen = new int[count];
        var rising = new bool[count];
        var young = new bool[count];
        float longest = 0f;
        for (int i = 0; i < count; i++)
        {
            done[i] = -1;
            last[i] = -1;
            rising[i] = true;
            longest = Mathf.Max(longest, Typical(plants[i]) / plants[i].Numbers.Growth.MediumMps);
        }
        for (int t = 0; t < Mathf.RoundToInt((longest + 1f) / Tick); t++)
        {
            await Ticks(1);
            for (int i = 0; i < count; i++)
            {
                HauntedVine body = bodies[i];
                if (done[i] < 0 && body.Stage == HauntedObstacle.Phase.Standing) done[i] = t + 1;
                if (body.Art is not ObstacleArt art || body.Stage != HauntedObstacle.Phase.Growing) continue;
                int frame = body.Shown(art, body.GrownPx / body.LookPx).Frame;
                if (frame < 0) continue;
                if (frame < last[i]) rising[i] = false;
                if (frame != last[i]) seen[i]++;
                if (frame >= art.YoungFrame) young[i] = true;
                last[i] = frame;
            }
        }
        var times = new List<string>();
        for (int i = 0; i < count; i++)
        {
            HauntedVine body = bodies[i];
            HauntedVineNumbers n = plants[i].Numbers;
            float want = Typical(plants[i]) / n.Growth.MediumMps;
            Expect(done[i] > 0 && Mathf.Abs(done[i] * Tick - want) < 0.1f,
                $"family: the {plants[i].Name} grows {Typical(plants[i]):0.##} m in {done[i] * Tick:0.00} s; its file's {n.Growth.MediumMps} m/s takes {want:0.00}");
            if (body.Art is ObstacleArt art)
            {
                Expect(rising[i] && young[i] && seen[i] >= art.Frames / 2,
                    $"family: growing, the {plants[i].Name} shows its own frames in order, through its young stage ({seen[i]} of {art.Frames} frames, in order {rising[i]}, past frame {art.YoungFrame} {young[i]})");
                Expect(body.Shown(art, 1f) == (2, -1), $"family: at rest the {plants[i].Name} is its grown still");
            }
            times.Add($"{plants[i].ArtStem} {Typical(plants[i]):0.#} m in {done[i] * Tick:0.00} s");
        }

        // Its touch is its file's.
        var touches = new List<string>();
        for (int i = 0; i < count; i++)
        {
            HauntedVine body = bodies[i];
            HauntedVineNumbers n = plants[i].Numbers;
            _hits.Clear();
            CharacterController player = Player(stage, 14f * i - 0.8f);
            int waited = 0;
            while (HitsBy(body, player).Count == 0 && waited < 120) { await Ticks(1); waited++; }
            List<HitCue> struck = HitsBy(body, player);
            Expect(struck.Count > 0, $"family: the grown {plants[i].Name} strikes a fighter who touches it");
            if (struck.Count > 0)
            {
                HitCue first = struck[0];
                float stun = _stunAtHit.TryGetValue(first, out float s) ? s : -1f;
                Expect(Mathf.Abs(first.Damage - n.Touch.Damage) < 0.01f && Mathf.Abs(first.Knockback.Length() - Units.Px(n.Touch.KnockbackMps)) < 1f
                       && Mathf.Abs(stun - n.Touch.StunSec) < 0.05f,
                    $"family: the {plants[i].Name}'s touch is {first.Damage} damage, {M(first.Knockback.Length())} m/s, {stun:0.00} s; its file says {n.Touch.Damage}, {n.Touch.KnockbackMps}, {n.Touch.StunSec}");
                touches.Add($"{plants[i].ArtStem} {first.Damage}");
            }
            player.QueueFree();
            await Ticks(2);
        }

        // Cut down it is its sprout; it rests its file's time and grows back in its file's time.
        foreach (HauntedVine body in bodies) body.CutDown();
        await Ticks(1);
        var rest = new int[count];
        var back = new int[count];
        float wait = 0f;
        for (int i = 0; i < count; i++)
        {
            Expect(bodies[i].Stage == HauntedObstacle.Phase.Stump && bodies[i].Cuts == 1 && (bodies[i].Art == null || bodies[i].Shown(bodies[i].Art, 0f) == (0, -1)),
                $"family: cut down, the {plants[i].Name} is its sprout, resting ({bodies[i].Stage})");
            rest[i] = -1;
            back[i] = -1;
            wait = Mathf.Max(wait, plants[i].Numbers.Body.RestSec + Typical(plants[i]) / plants[i].Numbers.Growth.MediumMps);
        }
        for (int t = 1; t <= Mathf.RoundToInt((wait + 1f) / Tick); t++)
        {
            await Ticks(1);
            for (int i = 0; i < count; i++)
            {
                if (rest[i] < 0 && bodies[i].Stage != HauntedObstacle.Phase.Stump) rest[i] = t;
                if (rest[i] >= 0 && back[i] < 0 && bodies[i].Stage == HauntedObstacle.Phase.Standing) back[i] = t;
            }
        }
        var rests = new List<string>();
        for (int i = 0; i < count; i++)
        {
            HauntedVineNumbers n = plants[i].Numbers;
            float grow = Typical(plants[i]) / n.Growth.MediumMps;
            Expect(rest[i] > 0 && Mathf.Abs(rest[i] * Tick - n.Body.RestSec) < 0.1f,
                $"family: the {plants[i].Name} rests {rest[i] * Tick:0.00} s; its file says {n.Body.RestSec}");
            Expect(back[i] > 0 && Mathf.Abs((back[i] - rest[i]) * Tick - grow) < 0.15f && bodies[i].Growths == 2
                   && Mathf.Abs(bodies[i].GrownPx - Units.Px(Typical(plants[i]))) < 1f && Mathf.Abs(bodies[i].Hp - bodies[i].MaxHp) < 0.01f,
                $"family: the {plants[i].Name} grows back to {M(bodies[i].GrownPx)} m in {(back[i] - rest[i]) * Tick:0.00} s (its file's speed takes {grow:0.00}), whole again ({bodies[i].Hp}/{bodies[i].MaxHp})");
            rests.Add($"{plants[i].ArtStem} {rest[i] * Tick:0.0} s");
        }

        // A body too thick for one plant (a gate's vine) is two DIFFERENT plants side by side: the
        // plant and the next smaller of its family, neither the other turned over. The smallest has
        // none smaller: another of its own, smaller.
        var gateSpec = new ObstacleSpec { Direction = GrowDirection.Up, LengthM = Typical(HauntedVineFamily.Vine), ThicknessM = HauntedVineFamily.MaxThicknessM, Speed = GrowthSpeed.Fast, Grown = true };
        HauntedVine gate = Place(stage, HauntedVines.For(gateSpec), 70f, gateSpec, 1, "family_gate");
        var clumpSpec = gateSpec with { LengthM = Typical(plants[0]) };
        HauntedVine clump = Place(stage, HauntedVines.For(clumpSpec), 82f, clumpSpec, 1, "family_clump");
        await Ticks(3);
        IReadOnlyList<HauntedVine.PlantLook> pair = gate.Looks(), twins = clump.Looks();
        if (gate.Art != null)
        {
            Expect(pair.Count == 2 && pair[1].Plant.Id == gate.Plant.Id && pair[0].Plant.Id != gate.Plant.Id && pair[0].Plant.Id == gate.Companion.Id
                   && pair[0].AsidePx > 0f && pair[1].AsidePx < 0f,
                $"family: a vine {gateSpec.ThicknessM} m thick is two different plants side by side ({string.Join(" + ", pair.Select(l => l.Plant.Id))})");
            Expect(twins.Count == 2 && twins.All(l => l.Plant.Id == plants[0].Id) && twins[0].LookPx < twins[1].LookPx - 1f,
                $"family: the smallest plant, too thick for one, is two of its own, one smaller ({string.Join(" + ", twins.Select(l => $"{l.Plant.Id} {M(l.LookPx)} m"))})");
        }
        GD.Print($"  obstacle family grows  {string.Join(" · ", times)} · touch {string.Join(" · ", touches)} · rest {string.Join(" · ", rests)}, then each grows back · a {gateSpec.ThicknessM} m thick vine is {string.Join(" + ", pair.Select(l => l.Plant.ArtStem))}");
        await Strike(stage);
    }

    // ── 16. The Vine Zone deals the plants that fit ─────────────────────────────────────

    /// <summary>A floor <paramref name="width"/> cells wide under a Vine Zone <paramref name="rows"/> cells high.</summary>
    private static MapDocument ZoneDoc(int width, int rows)
    {
        const int floor = 20;
        MapDocument doc = MapDocument.CreateNew($"Vine Zone {rows} high");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = width;
        field.GridH = 24;
        for (int x = 0; x < width; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = x, Y = floor });
        for (int x = 2; x < width - 2; x++)
            for (int y = floor - rows; y < floor; y++)
                field.Tiles.Add(new PlacedTile { DefId = VineZoneRule, X = x, Y = y });
        return doc;
    }

    private void ProbeFamilyZone()
    {
        IReadOnlyList<VinePlant> plants = HauntedVineFamily.Plants;
        // The rule's table names every plant of the family by its kind, and each kind is that plant.
        bool rule = TileRegistry.TryGet(VineZoneRule, out TileDef zoneDef) && zoneDef.RuleProps?.SpawnTable != null;
        Expect(rule, "vine zone: the rule and its table are there");
        if (!rule) return;
        var plantOfKind = new Dictionary<string, VinePlant>();
        foreach ((string kindId, int weight) in zoneDef.RuleProps.SpawnTable)
        {
            if (!ObjectKindRegistry.TryGet(kindId, out ObjectKind kind) || !ObstacleSettings.Has(kind)) continue;
            plantOfKind[kindId] = ObstacleSettings.PlantOf(ObstacleSettings.Defaults(kind));
            Expect(weight > 0 && RuleResolver.Deals(RuleResolver.ObstacleDealer, kindId), $"vine zone: {kindId} is in the draw");
        }
        foreach (VinePlant plant in plants)
            Expect(plantOfKind.TryGetValue(KindOf(plant), out VinePlant named) && named.Id == plant.Id,
                $"vine zone: the table deals the {plant.Name} as {KindOf(plant)}, a kind whose own length is that plant ({(plantOfKind.TryGetValue(KindOf(plant), out VinePlant p) ? p.Id : "not in the table")})");

        // Where everything has room, every plant is dealt, each at a whole length of its own span,
        // and the same seed deals the same, in the same order.
        MapDocument tall = ZoneDoc(44, 14);
        var dealtPlants = new Dictionary<string, int>();
        int vines = 0;
        for (int seed = 0; seed < 24; seed++)
        {
            RuleResolver.ForPlay(tall, new DetRandom("family:" + seed), out List<ResolvedSpawn> dealt, 4);
            RuleResolver.ForPlay(tall, new DetRandom("family:" + seed), out List<ResolvedSpawn> again, 4);
            Expect(Signature(dealt) == Signature(again), $"vine zone: seed {seed} deals the same plants, in the same order, twice ({Signature(dealt)} / {Signature(again)})");
            foreach (ResolvedSpawn spawn in dealt)
            {
                if (!plantOfKind.TryGetValue(spawn.DefId, out VinePlant plant) || spawn.Object?.Props == null) continue;
                ObstacleSpec spec = ObstacleSpec.FromProps(spawn.Object.Props, new ObstacleSpec());
                (int least, int most) = HauntedVineFamily.WholeLengths(plant);
                Expect(HauntedVineFamily.For(spec.LengthM).Id == plant.Id && spec.LengthM >= least && spec.LengthM <= most && spec.LengthM == Mathf.Round(spec.LengthM),
                    $"vine zone: a {spawn.DefId} was dealt {spec.LengthM} m long, which is a {HauntedVineFamily.For(spec.LengthM).Id}; the {plant.Name} is {least} to {most} m");
                dealtPlants[plant.Id] = dealtPlants.TryGetValue(plant.Id, out int n) ? n + 1 : 1;
                vines++;
            }
        }
        Expect(plants.All(p => dealtPlants.ContainsKey(p.Id)),
            $"vine zone: with room for everything, 24 fights deal every plant of the family ({string.Join(", ", dealtPlants.Select(d => $"{d.Value} {d.Key}"))})");

        // A plant is dealt only where it fits: a zone as high as a plant's longest deals nothing taller.
        var fits = new List<string>();
        for (int i = 0; i < plants.Count - 1; i++)
        {
            int rows = (int)Mathf.Floor(plants[i].Numbers.Body.MaxLengthM);
            MapDocument low = ZoneDoc(30, rows);
            int dealtHere = 0, tooTall = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                RuleResolver.ForPlay(low, new DetRandom("low:" + seed), out List<ResolvedSpawn> dealt, 1);
                Expect(dealt.Count > 0, $"vine zone: a zone {rows} m high deals something in seed {seed}");
                foreach (ResolvedSpawn spawn in dealt)
                {
                    dealtHere++;
                    bool vine = plantOfKind.TryGetValue(spawn.DefId, out VinePlant plant);
                    float length = spawn.Object?.Props == null ? float.MaxValue : ObstacleSpec.FromProps(spawn.Object.Props, new ObstacleSpec()).LengthM;
                    if (!vine || length > rows || plants.ToList().FindIndex(p => p.Id == plant.Id) > i) tooTall++;
                }
            }
            Expect(tooTall == 0, $"vine zone: a zone {rows} m high deals only what fits it, nothing taller than the {plants[i].Name} ({tooTall} of {dealtHere} did not fit)");
            fits.Add($"{rows} m high: {dealtHere}, none over the {plants[i].ArtStem}");
        }
        GD.Print($"  obstacle family zone   24 fights with room for all: {vines} vines ({string.Join(", ", plants.Select(p => $"{(dealtPlants.TryGetValue(p.Id, out int n) ? n : 0)} {p.ArtStem}"))}) · {string.Join(" · ", fits)} · the same seed deals the same");
    }

    // ── 17. A map's copy is the plant its length makes ──────────────────────────────────

    private async Task ProbeFamilyMap()
    {
        IReadOnlyList<VinePlant> plants = HauntedVineFamily.Plants;
        MapDocument doc = MapDocument.CreateNew("Vine family build check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = 90;
        field.GridH = 24;
        for (int x = 0; x < 90; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = x, Y = 20 });
        field.Objects = new List<PlacedObject>();
        var want = new List<(string Id, string Kind, float? LengthM, VinePlant Plant)>();
        void Copy(string kind, float? lengthM, VinePlant plant)
        {
            string id = "copy" + want.Count;
            var o = new PlacedObject { Id = id, Kind = kind, X = (4f + 5f * want.Count) * MapGrid.PixelsPerCell, Y = 20f * MapGrid.PixelsPerCell };
            if (lengthM is float length)
                ObstacleSettings.Apply(o, new ObstacleSpec { Direction = GrowDirection.Up, LengthM = length, ThicknessM = 1f, Speed = GrowthSpeed.Medium, Grown = true });
            field.Objects.Add(o);
            want.Add((id, kind, lengthM, plant));
        }
        string vineKind = KindOf(HauntedVineFamily.Vine);
        foreach (VinePlant plant in plants)
        {
            Copy(KindOf(plant), null, plant);                    // each kind as the library drops it: its own plant
            Copy(vineKind, Typical(plant), plant);               // the one old kind at each plant's length: that plant
        }
        Copy(KindOf(plants[0]), Typical(plants[^1]), plants[^1]);   // the smallest's kind, lengthened: the tallest
        Copy(KindOf(plants[^1]), Typical(plants[0]), plants[0]);    // and the tallest's kind, shortened: the smallest
        Copy(vineKind, plants[1].Numbers.Body.MaxLengthM, plants[1]);   // on the line between two: the smaller

        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapRuntime.Build(doc, world, hazards, new MapFight(1, new DetRandom("family build")));
        await Ticks(3);
        var built = new Dictionary<string, HauntedVine>();
        foreach (Node n in GetTree().GetNodesInGroup(HauntedObstacle.Group))
            if (n is HauntedVine vine && world.IsAncestorOf(vine)) built[vine.Name.ToString()] = vine;
        int right = 0;
        foreach ((string id, string kind, float? lengthM, VinePlant plant) in want)
        {
            bool found = built.TryGetValue(id + "_" + ObstacleSettings.VineBehaviour, out HauntedVine vine);
            bool ok = found && vine.GetType().Name == plant.Id && vine.Plant.Id == plant.Id && (lengthM is not float length || Mathf.Abs(vine.FullPx - Units.Px(length)) < 1f);
            Expect(ok, $"map: a copy of {kind}{(lengthM is float l ? $" made {l:0.##} m long" : " as the library drops it")} is a {plant.Id} in play "
                       + (found ? $"(it is a {vine.GetType().Name}, {M(vine.FullPx)} m)" : "(it was not built)"));
            if (ok) right++;
        }
        GD.Print($"  obstacle family map    {right} of {want.Count} copies are the plant their length makes: each kind as dropped, the old kind at every plant's length, a bush's kind lengthened, the line between two");
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(2);
    }
}
