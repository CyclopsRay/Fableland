namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §10 — the editor's Objects mode, driven the way a hand drives it: the real
/// MapEditor scene is opened on the demo map, and key presses and mouse clicks, drags and releases
/// are pushed into its viewport. Every step is checked (place, pick, snapped drag, drop onto a
/// surface, flip, nudge, turn by the handle, duplicate, delete, reorder, box select, Tab through a
/// stack, attach to a socket, detach, undo back to the map as it was). With `--shots=<dir>` (in a
/// window) it also saves a picture after each step.
///
///     HOME=/scratch Godot --headless --path . res://Scenes/MapCreation/ObjectEditorCheck.tscn     # exit 0 = clean
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1600x900 \
///       res://Scenes/MapCreation/ObjectEditorCheck.tscn -- --shots=/abs/dir
///
/// It writes the demo map into `user://maps_1m` to open it, so ALWAYS run it under a scratch HOME.
/// </summary>
public partial class ObjectEditorCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;
    private int _shotIndex;
    private MapEditor _editor;
    private GridView _view;
    private EditorState _state;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg.Substring(8);
        if (_shots != null) Directory.CreateDirectory(_shots);
        if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = false;

        try { await Run(); }
        catch (Exception e) { _problems.Add("the editor check threw: " + e); }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0 ? $"ObjectEditorCheck: OK ({_checks} checks)" : $"ObjectEditorCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Run()
    {
        string user = ProjectSettings.GlobalizePath("user://");
        Expect(!user.Contains("/Library/Application Support/Godot/app_userdata/Fableland") || OS.GetEnvironment("HOME").Contains("scratch"),
            "the editor check must run under a scratch HOME (it writes user://maps_1m)");
        MapDocument demo = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/Dev/objects_demo.json"), out _);
        Expect(demo != null, "the demo map does not load");
        if (demo == null) return;
        demo.Id = "objects_editor_check";
        MapJson.Save(demo, UserMapStore.SavePath(user, demo.Id));
        MapDocument original = MapJson.Load(UserMapStore.SavePath(user, demo.Id), out _);

        // The palette's memory (favourites, recent) is the owner's, in user://: start from none.
        string prefs = ProjectSettings.GlobalizePath("user://object_library.json");
        if (OS.GetEnvironment("HOME").Contains("scratch") && File.Exists(prefs)) File.Delete(prefs);

        EditorLaunch.MapId = demo.Id;
        _editor = ResourceLoader.Load<PackedScene>("res://Scenes/MapCreation/MapEditor.tscn").Instantiate<MapEditor>();
        AddChild(_editor);
        await Frames(3);
        _view = FindChild<GridView>(_editor);
        _state = _view?.State;
        Expect(_view != null && _state != null, "the editor has no canvas");
        if (_state == null) return;
        MapLayerData field = _state.CurrentLayer;
        Expect(field?.Role == MapLayerData.RoleBattlefield && field.Objects?.Count == 22, "the editor opened the demo map on its battlefield");
        _view.ZoomReset();
        CenterOn(new Vector2(Units.Px(22f), Units.Px(16f)));
        await Frames(2);

        // The library shows from the first frame, on the tiles for the brush the editor opens with.
        Expect(_state.ActiveTool == EditorState.EditorTool.Paint && _editor.TilesShown && _editor.ObjectPalette.Shown,
            $"the library shows from the editor's first frame, on its tiles for the brush ({_state.ActiveTool}, tiles {_editor.TilesShown}, shown {_editor.ObjectPalette.Shown})");

        // O: the Objects mode, its palette in the dock.
        await Key(Godot.Key.O);
        Expect(_state.ActiveTool == EditorState.EditorTool.Objects, "O enters the Objects mode");
        await Shot("objects_mode");

        // The palette's classification and the library built on it (§10a).
        CheckCatalogue();
        await CheckLibrary(prefs);
        await CheckOneLibrary();
        CheckCopyClock();

        // Place: arm a kind, click.
        _state.ObjectBrushKind = "vk.castle_tub_tree";
        _state.ObjectSnapIndex = 2;   // ¼ m
        _state.RaiseStateChanged();
        await Click(new Vector2(Units.Px(19.1f), Units.Px(21.95f)));
        string tubId = field.Objects[^1].Id;
        PlacedObject placed = Obj(tubId);
        Expect(field.Objects.Count == 23 && placed.Kind == "vk.castle_tub_tree", "a click places the armed kind");
        Expect(Math.Abs(placed.X - Units.Px(19f)) < 0.01f && Math.Abs(placed.Y - Units.Px(22f)) < 0.01f,
            $"a placed object snaps to ¼ m (at {placed.X / 64f:0.###}, {placed.Y / 64f:0.###} m)");
        Expect(_state.ObjectSelection.Count == 1 && _state.ObjectSelection.Contains(tubId), "a placed object is selected");
        await Shot("placed");

        // Shift: drop onto the surface below — the sloped plank.
        _state.ObjectBrushKind = "core.goal";
        await Hold(Godot.Key.Shift, true);
        await Click(new Vector2(Units.Px(18f), Units.Px(6f)));
        await Hold(Godot.Key.Shift, false);
        PlacedObject dropped = field.Objects[^1];
        float plank = Units.Px(22f - 9.75f);
        Expect(dropped.Kind == "core.goal" && Math.Abs(dropped.Y - plank) < 1.5f, $"Shift drops a placed object onto the plank below (y {dropped.Y:0.#}, plank {plank:0.#})");
        await Key(Godot.Key.Escape);
        Expect(_state.ObjectBrushKind == null, "Esc puts the armed kind down");

        // Pick and drag (snapped).
        placed = Obj(tubId);
        await Click(new Vector2(placed.X, placed.Y - Units.Px(2.5f)));
        Expect(_state.ObjectSelection.Count == 1 && _state.ObjectSelection.Contains(tubId), "a click on an object's art picks it");
        int stepsBefore = UndoDepth();
        await Drag(new Vector2(placed.X, placed.Y - Units.Px(2.5f)), new Vector2(placed.X + Units.Px(2.1f), placed.Y - Units.Px(2.5f)));
        Expect(Math.Abs(Obj(tubId).X - Units.Px(21f)) < 0.01f, $"dragging moves the object by the snapped distance (x {Obj(tubId).X / 64f:0.###} m)");
        Expect(UndoDepth() == stepsBefore + 1, "one drag is one undo step");
        await Shot("moved");

        // F flips; arrows nudge 1 px, Shift+arrow ¼ m.
        await Key(Godot.Key.F);
        Expect(Obj(tubId).FlipX, "F flips the selection");
        float x0 = Obj(tubId).X;
        await Key(Godot.Key.Right);
        await Key(Godot.Key.Right, shift: true);
        Expect(Math.Abs(Obj(tubId).X - (x0 + 17f)) < 0.01f, "arrows nudge 1 px, Shift+arrow a quarter metre");

        // Turn by the handle (Shift: 15° steps).
        placed = Obj(tubId);
        ObjectKindRegistry.TryGet(placed.Kind, out ObjectKind tub);
        Vector2 handle = _view.RotateHandleOf(placed, tub, ObjectPlacement.FrameOf(placed, ObjectPlacement.Index(field)));
        Vector2 pivot = new(placed.X, placed.Y);
        Vector2 turned = pivot + (_view.ScreenToWorld(handle) - pivot).Rotated(Mathf.DegToRad(40f));
        await Hold(Godot.Key.Shift, true);
        await DragScreen(handle, _view.WorldToScreen(turned));
        await Hold(Godot.Key.Shift, false);
        Expect(Math.Abs(Obj(tubId).Rot - 45f) < 0.01f, $"the handle turns the object, in 15° steps with Shift (turned {Obj(tubId).Rot:0.#}°)");
        await Shot("turned");

        // Duplicate, reorder, delete.
        await Key(Godot.Key.D, ctrl: true);
        string copyId = field.Objects[^1].Id;
        Expect(field.Objects.Count == 25 && Obj(copyId).Kind == "vk.castle_tub_tree" && copyId != tubId &&
               Math.Abs(Obj(copyId).X - Obj(tubId).X - 64f) < 0.01f, "Ctrl+D duplicates the selection a metre over");
        await Key(Godot.Key.Bracketleft);
        Expect(field.Objects[^2].Id == copyId, "[ sends the selection one step back in the draw order");
        await Key(Godot.Key.Delete);
        Expect(field.Objects.Count == 24 && Obj(copyId) == null, "Delete removes the selection");

        // Box select, then Tab through a stack (the dome under the pool, picked by collider).
        await Drag(new Vector2(Units.Px(30.5f), Units.Px(1f)), new Vector2(Units.Px(47.5f), Units.Px(22.4f)));
        Expect(_state.ObjectSelection.Count >= 3, $"a drag on empty canvas selects by box ({_state.ObjectSelection.Count} selected)");
        _state.ShowEffectAreas = true;
        _state.RaiseStateChanged();
        CenterOn(new Vector2(Units.Px(50f), Units.Px(16f)));
        await Frames(1);
        await Click(new Vector2(Units.Px(60.5f), Units.Px(21.5f)));
        string first = One();
        await Key(Godot.Key.Tab);
        Expect(first != null && One() != null && One() != first, "Tab picks the next object under the cursor");
        await Shot("overlays");

        // Attach a goal to the tower's balcony socket by dragging it there; then detach.
        string goalId = field.Objects.Find(o => o.Kind == "core.goal" && o.Parent == null && o.Prop("for") == "claim,protect")?.Id;
        string towerId = field.Objects.Find(o => o.Kind == "vk.castle_tower")?.Id;
        Expect(goalId != null && towerId != null, "the demo map has its annex goal and its tower");
        if (goalId != null && towerId != null)
        {
            CenterOn(new Vector2(Units.Px(34f), Units.Px(16f)));
            await Frames(1);
            ObjectKindRegistry.TryGet("vk.castle_tower", out ObjectKind towerKind);
            SocketDef goalSocket = towerKind.Sockets.Find(s => s.Name == "goal");
            MapPoint socket = ObjectPlacement.FrameOf(Obj(towerId), ObjectPlacement.Index(field)).Apply(goalSocket.Point);
            PlacedObject goal = Obj(goalId);
            Vector2 from = new(goal.X, goal.Y - Units.Px(1f));
            await Click(from);
            await Drag(from, new Vector2(socket.X + 3f, socket.Y - Units.Px(1f) + 2f), shot: "attaching");
            goal = Obj(goalId);
            Expect(goal.Parent == towerId && goal.Socket == "goal" && goal.X == 0f && goal.Y == 0f,
                $"dropping an object on a socket attaches it (parent '{goal.Parent}', socket '{goal.Socket}')");
            await Shot("attached");
            ObjectActions.Detach(_state);
            goal = Obj(goalId);
            Expect(goal.Parent == null && Math.Abs(goal.X - socket.X) < 0.05f && Math.Abs(goal.Y - socket.Y) < 0.05f,
                "Detach leaves it where it stood");
        }

        // Undo everything: the map is what it was.
        while (_state.Commands.CanUndo) _state.Commands.Undo();
        _state.RaiseStateChanged();
        List<string> diff = MapJson.Differences(original, _state.Document);
        diff.RemoveAll(d => d.Contains("ModifiedUtc"));
        Expect(diff.Count == 0 && ObjectsSame(original, _state.Document), "undoing every step gives back the map as it was" +
            (diff.Count > 0 ? ": " + string.Join(", ", diff) : ""));

        _editor.QueueFree();
        await Frames(1);
    }

    /// <summary>§7: the canvas runs each copy on its own clock (`PhaseSec`) — of two windmills, the one
    /// 4.5 s ahead shows its sails' sockets where the other's are 4.5 s later (a quarter turn on), not
    /// where they are now. A layer of its own: the document is untouched.</summary>
    private void CheckCopyClock()
    {
        var layer = new MapLayerData
        {
            Role = MapLayerData.RoleBattlefield, GridW = 80, GridH = 40,
            Objects = new List<PlacedObject>
            {
                new() { Id = "w1", Kind = "vk.windmill", X = Units.Px(20f), Y = Units.Px(30f) },
                new() { Id = "w2", Kind = "vk.windmill", X = Units.Px(50f), Y = Units.Px(30f), PhaseSec = 4.5f },
            },
        };
        double before = _state.MotionTime;
        Dictionary<string, Vector2> Tips(double t)
        {
            _state.MotionTime = t;
            var tips = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            foreach ((PlacedObject owner, string socket, Vector2 world) in _view.SocketsOf(layer))
                if (socket.StartsWith("sails/", StringComparison.Ordinal)) tips[owner.Id + ":" + socket] = world - new Vector2(owner.X, owner.Y);
            return tips;
        }
        Dictionary<string, Vector2> now = Tips(2.0), later = Tips(6.5);
        _state.MotionTime = before;
        bool shifted = now.Count == 8, apart = false;
        foreach ((string key, Vector2 at) in now)
        {
            if (!key.StartsWith("w2:", StringComparison.Ordinal)) continue;
            string twin = "w1:" + key.Substring(3);
            shifted &= later.TryGetValue(twin, out Vector2 ahead) && ahead.DistanceTo(at) < 0.05f;
            apart |= now.TryGetValue(twin, out Vector2 same) && same.DistanceTo(at) > Units.Px(1f);
        }
        Expect(shifted && apart, $"the canvas runs each copy on its own clock: a windmill 4.5 s ahead shows its sails where the other's are 4.5 s later ({now.Count} sail sockets)");
    }

    // ---------------------------------------------------------------- the object library (§10a)

    /// <summary>The classification in data: the catalogue is whole, the areas are the realm's,
    /// families group their variants in order with labels and roles, sizes come from the art
    /// (parts included), and what a kind does is read from its colliders, parts and behaviours.</summary>
    private void CheckCatalogue()
    {
        List<string> problems = ObjectCatalogue.Validate();
        Expect(problems.Count == 0, "the object catalogue validates: " + string.Join("; ", problems));
        Expect(ObjectCatalogue.TryGetRealm("vk", out CatalogueRealm vk) &&
               string.Join(",", vk.Areas.ConvertAll(a => a.Id)) == "shore,harbour,lower_town,orchard,hill,city,garden,castle",
            "the Vanilla Kingdom's areas are shore, harbour, lower town, orchard, hill, city, garden, castle");
        int filed = 0, vkKinds = 0;
        foreach (ObjectKind k in ObjectKindRegistry.FileKinds)
        {
            if (k.Realm != "vk") continue;
            vkKinds++;
            if (ObjectCatalogue.FamilyOf(k) is ObjectFamily f && f.Areas.Count > 0 && !f.Areas[0].Unsorted) filed++;
        }
        Expect(vkKinds >= 85 && filed == vkKinds, $"every VK kind sits in an area ({filed} of {vkKinds})");

        ObjectFamily cloud = ObjectCatalogue.Family("vk.cloud");
        Expect(cloud != null && string.Join(",", cloud.Variants.ConvertAll(v => v.Label)) == "S,S B,M,M B,L,L B" &&
               cloud.Variants[0].Role == VariantRole.Base && cloud.Variants[1].Role == VariantRole.Alternate && cloud.Variants[2].Role == VariantRole.Size,
            "the cloud family: six variants S … L B in order, S B an alternate, M a size" +
            (cloud == null ? "" : $" (got {string.Join(",", cloud.Variants.ConvertAll(v => $"{v.Label}:{v.Role}"))})"));
        ObjectFamily palm = ObjectCatalogue.FamilyOf("vk.palm_coconut_lean_r_b");
        Expect(palm?.Id == "vk.palm_coconut" && palm.Variants.Count == 6 && palm.Variants[0].Kind.Id == "vk.palm_coconut" &&
               palm.Variants[0].Label == "A" && palm.VariantOf("vk.palm_coconut_lean_r_b")?.Label == "Lean R B" &&
               palm.VariantOf("vk.palm_coconut_lean_l")?.Role == VariantRole.Alternate,
            "the palm family: the base first as A, Lean R B labelled, a lean an alternate");
        ObjectFamily cottage = ObjectCatalogue.Family("vk.cottage_pitched");
        Expect(cottage != null && string.Join(",", cottage.Variants.ConvertAll(v => v.Label)) == "S,M,L" &&
               cottage.Variants[1].Role == VariantRole.Size, "the pitched cottages: S, M, L, sizes");

        ObjectSize? mill = ObjectCatalogue.SizeOf(Kind("vk.windmill"));
        Expect(mill is ObjectSize m && m.WidthM > 20f && m.HeightM > 20f, $"the windmill's size takes in its sails ({mill?.Text})");
        Expect(ObjectCatalogue.SizeOf(Kind("vk.cloud_s")) is ObjectSize c && Math.Abs(c.WidthM - 4f) < 0.05f, "a cloud S is 4 m wide");

        void Has(string id, ObjectFact want, ObjectFact not = ObjectFact.None)
        {
            ObjectFact f = ObjectFacts.Of(Kind(id));
            Expect((f & want) == want && (f & not) == 0, $"{id} does {ObjectFacts.Words(want)}{(not != ObjectFact.None ? " and not " + ObjectFacts.Words(not) : "")} (it does {ObjectFacts.Words(f)})");
        }
        // Buildings pass through (owner, 2026-12-01): the tower is scenery, its balcony and cap one-way.
        Has("vk.windmill", ObjectFact.Moving | ObjectFact.Standable | ObjectFact.Soft, ObjectFact.Solid);
        Has("vk.crane", ObjectFact.Standable, ObjectFact.Solid);
        Has("vk.crate_stack", ObjectFact.Standable, ObjectFact.Solid);   // only walls block (2026-12-04)
        Has("vk.cloud_s", ObjectFact.Standable | ObjectFact.Interactive, ObjectFact.Solid);
        Has("vk.palm_coconut", ObjectFact.Soft, ObjectFact.Standable | ObjectFact.Solid);
        Has("vk.pomegranate_tree", ObjectFact.SkyCover | ObjectFact.Interactive);
        Has("vk.colonnade_bay", ObjectFact.Screen | ObjectFact.Standable);
        Has("vk.fountain", ObjectFact.Standable | ObjectFact.Interactive, ObjectFact.Water | ObjectFact.Solid);   // its water throws you up (2026-12-04)
        Has("vk.campfire", ObjectFact.Hazard);
        Has("vk.stone_wall_low", ObjectFact.Solid | ObjectFact.Standable);
        Has("vk.beach_grass", ObjectFact.ArtOnly, ObjectFact.Standable);
        Has("core.goal", ObjectFact.Marker, ObjectFact.ArtOnly);
        Has("core.grey_solid", ObjectFact.Greybox | ObjectFact.Solid | ObjectFact.Standable);
        Has("core.grey_water", ObjectFact.Greybox | ObjectFact.Water, ObjectFact.Soft);

        // The whole table, for a reader of the log (what the palette files where).
        foreach (ObjectFamily f in ObjectCatalogue.Families)
            foreach (ObjectVariant v in f.Variants)
                GD.Print($"  library  {v.Kind.Id,-28} {(f.HasVariants ? f.Id + " " + v.Label + " (" + v.Role.ToString().ToLowerInvariant() + ")" : ""),-36} " +
                         $"{string.Join("/", f.Areas.ConvertAll(a => a.Id)),-18} {v.Kind.Category,-11} {v.Size?.Text ?? "-",-14} {ObjectFacts.Words(ObjectFacts.Of(v.Kind))}");
    }

    /// <summary>The palette as a hand uses it: browse, search, filter, families and their variants,
    /// recent and favourites (kept in user://), the large preview, tile kinds apart, the dock.</summary>
    private async Task CheckLibrary(string prefsPath)
    {
        ObjectPalettePanel lib = _editor.ObjectPalette;
        Expect(lib != null, "the editor has an object palette");
        if (lib == null) return;
        lib.SelectRealm("vk");
        lib.SelectPlace(ObjectLibrary.AllKey);
        await Frames(2);

        // The layout (owner, 2026-12-01): a narrow icon rail, the library in the right column, no
        // bottom dock in the Objects mode — the map runs down to the status bar.
        Expect(_editor.LibraryShown && !_editor.TilesShown && _editor.Rail.OffsetRight <= 48f,
            $"in the Objects mode the right column shows the library and the rail is narrow (rail {_editor.Rail.OffsetRight} px)");
        Expect(lib.Rect.Size.X > 250f && lib.Rect.Size.Y > 400f, $"the library fills the right column ({lib.Rect.Size})");
        await CheckRail();

        // All: every area of the realm in order, then the shared markers and greyboxes.
        var areaTitles = new List<string>();
        foreach (LibrarySection s in lib.Sections) if (s.Level == 0) areaTitles.Add(s.Title);
        Expect(string.Join(",", areaTitles) == "Shore,Harbour,Lower town,Orchard,Hill,City,Garden,Castle,Markers,Greybox",
            $"All shows every area, then the shared ones ({string.Join(",", areaTitles)})");
        Expect(lib.TileOf("vk.cloud") != null && lib.TileOf("vk.cloud_m") == null, "a family is one tile (the cloud, not each cloud)");
        await Shot("library_all");

        // An area: its categories, each family of it.
        lib.SelectPlace("vk/shore");
        await Frames(1);
        bool shoreOnly = lib.Sections.Count > 0;
        foreach (LibrarySection s in lib.Sections)
            foreach (LibraryEntry e in s.Entries)
                shoreOnly &= s.Level == 1 && e.Family.Areas.Exists(a => a.Key == "vk/shore");
        Expect(shoreOnly && lib.Sections[0].Title == "Structures", "an area shows its own families by category");
        await Shot("library_shore");

        // Search: across names, ids, tags and families; a search looks through every area.
        lib.SetQuery("palm");
        Expect(string.Join(",", lib.ShownKeys()) == "vk.palm_coconut", $"'palm' finds the palm family ({string.Join(",", lib.ShownKeys())})");
        lib.SetQuery("lean r");
        Expect(lib.Sections.Count > 0 && new List<LibrarySection>(lib.Sections).Exists(s => s.Entries.Exists(e => e.Family.Id == "vk.palm_coconut" && e.Variants.Count == 2)),
            "'lean r' finds the two right-leaning palms");
        lib.SetQuery("cloud");
        List<string> clouds = lib.ShownKeys();
        Expect(clouds.Contains("vk.cloud") && clouds.Contains("core.grey_cloud"), $"'cloud' finds the cloud family and the cloud greybox ({string.Join(",", clouds)})");
        lib.SetQuery("rooftop");
        List<string> roofs = lib.ShownKeys();
        Expect(roofs.Contains("vk.cottage_pitched") && roofs.Contains("vk.house_harbour") && !roofs.Contains("vk.palm_coconut"), "a collider tag finds the kinds that carry it");
        await Shot("library_search");
        lib.SetQuery("");

        // Filters by what a kind does: each shown variant does all that is asked.
        lib.SelectPlace(ObjectLibrary.AllKey);
        lib.SetFilter("moving", true);
        List<string> moving = lib.ShownKeys();
        bool allMove = moving.Count > 0;
        foreach (string key in moving) allMove &= ObjectCatalogue.Family(key)?.Variants.Exists(v => (ObjectFacts.Of(v.Kind) & ObjectFact.Moving) != 0) == true;
        Expect(allMove && moving.Contains("vk.windmill") && !moving.Contains("vk.house_harbour"), $"Moves shows what moves ({string.Join(",", moving)})");
        // The VK kinds that move by their sidecars (2026-12-01): a whole boat bobs, the crane's net
        // travels, the bell swings when rung, the flame flickers, the jet surges.
        string[] movers = { "vk.boat_fishing", "vk.boat_rowing", "vk.boat_sail", "vk.crane", "vk.bell_tower", "vk.campfire", "vk.fountain" };
        Expect(Array.TrueForAll(movers, moving.Contains) && ObjectFacts.Doings(Kind("vk.boat_sail")).Contains("bob"),
            $"Moves lists the boats, the crane, the bell tower, the campfire and the fountain ({string.Join(",", moving)})");
        lib.SetFilter("moving", false);
        lib.SetFilter("standable", true);
        lib.SetFilter("hides", true);
        bool all = lib.Sections.Count > 0;
        foreach (LibrarySection s in lib.Sections)
            foreach (LibraryEntry e in s.Entries)
                foreach (ObjectVariant v in e.Variants)
                {
                    ObjectFact f = ObjectFacts.Of(v.Kind);
                    all &= (f & ObjectFact.Standable) != 0 && (f & (ObjectFact.Screen | ObjectFact.SkyCover)) != 0;
                }
        Expect(all && lib.ShownKeys().Contains("vk.colonnade"), "Stand + Hides shows only standable kinds that hide you (the colonnade among them)");
        await Shot("library_filters");
        lib.ClearFilters();

        // A family's variants: ▾ opens the strip; a pick arms it and the tile shows it from then on.
        await Frames(1);   // the tiles are laid out (a hand clicks ▾ on a tile it can see)
        Expect(lib.OpenVariants("vk.cloud") && lib.OpenVariantsFamily == "vk.cloud", "▾ opens a family's variants");
        await Shot("library_variants");
        Expect(lib.ChooseVariant("vk.cloud", "vk.cloud_m") && _state.ObjectBrushKind == "vk.cloud_m" && lib.OpenVariantsFamily == null,
            "picking a variant arms it and closes the strip");
        Expect(lib.TileOf("vk.cloud")?.GetChild(0) is ObjectKindPicture pic && pic.Kind?.Id == "vk.cloud_m" && lib.Prefs.Variants["vk.cloud"] == "vk.cloud_m",
            "the family's tile shows the variant picked");
        Expect(lib.TileOf("vk.cloud").ButtonPressed, "the armed family's tile is lit");
        await Key(Godot.Key.Escape);
        Expect(_state.ObjectBrushKind == null, "Esc puts the armed kind down");

        // A click on a tile arms its kind; a second click puts it down.
        Expect(lib.ArmFamily("vk.lifeguard_tower") && _state.ObjectBrushKind == "vk.lifeguard_tower", "a click on a tile arms its kind");
        lib.ArmFamily("vk.lifeguard_tower");
        Expect(_state.ObjectBrushKind == null, "a second click puts it down");

        // Recent: newest first, each kind alone (the variant that was used).
        lib.SelectPlace(ObjectLibrary.RecentKey);
        List<string> recent = lib.ShownKeys();
        Expect(recent.Count >= 2 && recent[0] == "vk.lifeguard_tower" && recent[1] == "vk.cloud_m", $"Recent lists what was picked, newest first ({string.Join(",", recent)})");

        // Favourites: ☆ keeps a family; the memory is the owner's file in user://.
        Expect(lib.ToggleFavourite("vk.windmill"), "☆ makes a favourite");
        lib.ToggleFavourite("vk.fountain");
        lib.SelectPlace(ObjectLibrary.FavouritesKey);
        Expect(string.Join(",", lib.ShownKeys()) == "vk.fountain,vk.windmill", $"Favourites lists them, newest first ({string.Join(",", lib.ShownKeys())})");
        ObjectLibraryPrefs saved = ObjectLibraryPrefs.Load(prefsPath);
        Expect(saved.Favourites.Contains("vk.windmill") && saved.Recent.Count >= 2 && saved.Variants.TryGetValue("vk.cloud", out string cm) && cm == "vk.cloud_m",
            "favourites, recent and chosen variants are kept in user://object_library.json");

        // The large preview: the kind with its colliders, its size and what it does.
        lib.SelectPlace("vk/hill");
        await Frames(1);
        Expect(lib.Hover("vk.windmill") && lib.PreviewKind?.Id == "vk.windmill", "hovering a tile shows it large");
        await Frames(1);
        Button millTile = lib.TileOf("vk.windmill");
        Expect(millTile != null && !lib.PreviewRect.Intersects(lib.Rect) && lib.PreviewRect.Size.Y > 250f,
            $"the preview is large and sits left of the library, leaving it in sight (preview {lib.PreviewRect}, library {lib.Rect})");
        await Frames(2);
        await Shot("library_preview");
        lib.HidePreview();

        // Tile kinds apart: only in their own place, each one a tile kind.
        bool noAdapters = true;
        foreach (LibrarySection s in lib.Sections) foreach (LibraryEntry e in s.Entries) noAdapters &= !e.Family.First.IsAdapter;
        lib.SelectPlace(ObjectLibrary.TilesKey);
        bool onlyAdapters = lib.Sections.Count > 0;
        foreach (LibrarySection s in lib.Sections) foreach (LibraryEntry e in s.Entries) onlyAdapters &= e.Family.First.IsAdapter;
        Expect(noAdapters && onlyAdapters, "tile kinds have their own place and nowhere else");
        await Shot("library_tiles");

        // A tile dragged onto the map: the map shows the kind under the cursor, and the drop
        // places it there, snapped, selected, as one undo step; the object bar shows for it.
        lib.SelectPlace(ObjectLibrary.AllKey);
        _state.ObjectSelection.Clear();
        _state.RaiseStateChanged();
        Expect(!_editor.ObjectBar.Shown, "the object bar hides while nothing is selected");
        var data = new Godot.Collections.Dictionary { [GridView.DragKey] = "vk.crate_stack" };
        Vector2 at = _view.WorldToScreen(new Vector2(Units.Px(26.1f), Units.Px(21.9f)));
        Expect(_view._CanDropData(at, data) && _view.DragKind == "vk.crate_stack", "dragging a tile over the map shows its kind there");
        int depth = UndoDepth(), objects = _state.CurrentLayer.Objects.Count;
        PlacedObject dropped = _view.DropKind("vk.crate_stack", at);
        await Frames(1);
        Expect(dropped != null && _state.CurrentLayer.Objects.Count == objects + 1 && UndoDepth() == depth + 1 &&
               Math.Abs(dropped.X - Units.Px(26f)) < 0.01f && Math.Abs(dropped.Y - Units.Px(22f)) < 0.01f,
            $"dropping a tile on the map places it there, snapped, as one undo step ({dropped?.X / 64f:0.##}, {dropped?.Y / 64f:0.##} m)");
        Expect(_editor.ObjectBar.Shown, "the object bar shows for the dropped (selected) object");
        await Shot("library_dropped");
        _state.Commands.Undo();
        _state.ObjectSelection.Clear();
        _state.RaiseStateChanged();
        Expect(_state.CurrentLayer.Objects.Count == objects, "undo takes the drop back");

        // Leave it as a hand would find it, and the dock as it was for the other tools.
        await Key(Godot.Key.B);
        await Frames(1);
        Expect(_editor.TilesShown && _editor.LibraryShown, "a terrain tool turns the one library to the tiles (there is no Tiles palette of its own)");
        await Shot("tiles_palette");

        // A layer's settings fold behind the ⚙ on its row.
        _editor.ShowRightTab(false);
        await Frames(1);
        Expect(!_editor.Layers.SettingsOpen, "the layer list opens with every layer's settings folded");
        _editor.Layers.ToggleSettings(_state.CurrentLayerIndex);
        await Frames(1);
        Expect(_editor.Layers.SettingsOpen, "the ⚙ on a layer's row shows its settings");
        await Shot("layer_settings");
        _editor.Layers.ToggleSettings(_state.CurrentLayerIndex);
        Expect(!_editor.Layers.SettingsOpen, "a second click folds them away");
        _editor.ShowRightTab(true);
        await Key(Godot.Key.O);
        _state.ObjectBrushKind = null;
        _state.RaiseStateChanged();
    }

    /// <summary>The icon rail (owner, 2026-12-01; 2026-12-04: no Move icon, names after 1 s): five
    /// icons; a name shows after a 1 s hover and goes with the mouse; a group's right-click choice
    /// becomes its tool, and a shortcut does too; V picks Objects.</summary>
    private async Task CheckRail()
    {
        IReadOnlyList<Button> rail = _editor.RailButtons;
        Expect(rail.Count == 5 && new List<Button>(rail).TrueForAll(b => b.Icon != null && string.IsNullOrEmpty(b.Text)),
            $"the rail is five icons, no Move ({rail.Count})");
        Expect(new List<Button>(rail).TrueForAll(b => !(HoverName.NameOf(b) ?? "").StartsWith("Move")), "no rail icon is the Move tool");
        Button objects = rail[0];
        objects.EmitSignal(Control.SignalName.MouseEntered);
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        Expect(HoverName.Shown == null, "no name before one second");
        await ToSignal(GetTree().CreateTimer(0.7), SceneTreeTimer.SignalName.Timeout);
        Expect(HoverName.Shown != null && HoverName.Shown.StartsWith("Objects (O"), $"after one second the icon's name shows ({HoverName.Shown})");
        await Shot("rail_name");
        objects.EmitSignal(Control.SignalName.MouseExited);
        Expect(HoverName.Shown == null, "the name goes with the mouse");

        _editor.ChooseRailTool(EditorState.EditorTool.Rect);
        await Frames(1);
        Button paint = rail[2];
        Expect(_state.ActiveTool == EditorState.EditorTool.Rect && paint.ButtonPressed && paint.Icon == EditorIcons.Get("rect") &&
               HoverName.NameOf(paint).StartsWith("Rectangle"), "a group's chosen tool is used and shown on its icon");
        await Key(Godot.Key.B);
        Expect(_state.ActiveTool == EditorState.EditorTool.Paint && paint.Icon == EditorIcons.Get("brush"), "a shortcut picks a group's tool and its icon follows");
        await Key(Godot.Key.V);
        Expect(_state.ActiveTool == EditorState.EditorTool.Objects && objects.ButtonPressed, "V (the old Move) picks Objects, which moves objects");
        await Key(Godot.Key.O);
    }

    /// <summary>One library (owner, 2026-12-04: "the previous tiles and library function are the
    /// same. Make them the same"): every tile carries a ⚙ for its kind's collision (an object kind's
    /// studio, a tile kind's effect area); a tile kind goes to the brush and a terrain tool turns the
    /// library to the tiles, with their rule zones; a tile kind's ⚙ reaches every copy of it placed
    /// as an object; a drag that starts on the tile selection moves it (no Move tool).</summary>
    private async Task CheckOneLibrary()
    {
        ObjectPalettePanel lib = _editor.ObjectPalette;
        if (lib == null) return;
        lib.SelectRealm("vk");
        lib.SelectPlace(ObjectLibrary.AllKey);
        await Frames(1);
        Expect(lib.GearOf("vk.windmill") != null && lib.GearOf("vk.cloud") != null && lib.GearOf("core.goal") == null,
            "an object kind's tile has a ⚙ (the windmill, the cloud family), a marker's has none");

        // ⚙ on an object kind: the collider studio, on that kind.
        Expect(lib.Configure(Kind("vk.windmill")), "the windmill's ⚙ answers");
        await Frames(2);
        ColliderStudio studio = FindChild<ColliderStudio>(_editor);
        Expect(studio != null && studio.Kind?.Id == "vk.windmill", $"an object kind's ⚙ opens it in the collider studio ({studio?.Kind?.Id})");
        await Shot("library_gear_studio");
        studio?.QueueFree();
        await Frames(1);

        // ⚙ on a haunted vine (KingdomOfHorror.gdd §7.2): its settings, not a collision — with nothing of
        // it selected, for the next copy placed, which gets them with the shape the editor draws.
        lib.SelectRealm("kh");
        lib.SelectPlace(ObjectLibrary.AllKey);
        await Frames(1);
        Expect(lib.GearOf("kh.haunted_vine") != null, "the haunted vine's tile has a ⚙ (its settings)");
        _state.ObjectSelection.Clear();
        Expect(lib.Configure(Kind("kh.haunted_vine")) && _editor.ObstacleSettingsPanel?.KindId == "kh.haunted_vine",
            "the vine's ⚙ opens its settings");
        var wanted = new Fableland.Data.ObstacleSpec { Direction = Fableland.Data.GrowDirection.Left, LengthM = 7f, ThicknessM = 2f,
            Speed = Fableland.Data.GrowthSpeed.Fast, Grown = true };
        _editor.ObstacleSettingsPanel?.Fill(wanted);
        // The length decides which plant of the vine's family a copy is (KingdomOfHorror.gdd §5.2a): the ⚙ says so,
        // and every kind of the family has the same ⚙.
        Fableland.Data.VinePlant sevenMetres = Fableland.Data.HauntedVineFamily.For(7f);
        Expect(_editor.ObstacleSettingsPanel?.PlantShown?.StartsWith(sevenMetres.Name) == true,
            $"the vine's ⚙ says which plant a 7 m vine is ({_editor.ObstacleSettingsPanel?.PlantShown}; it is the {sevenMetres.Name})");
        _editor.ObstacleSettingsPanel?.Fill(wanted with { LengthM = Fableland.Data.HauntedVineFamily.MinLengthM });
        Expect(_editor.ObstacleSettingsPanel?.PlantShown?.StartsWith(Fableland.Data.HauntedVineFamily.Plants[0].Name) == true,
            $"at the family's least length the ⚙ says the smallest plant ({_editor.ObstacleSettingsPanel?.PlantShown})");
        _editor.ObstacleSettingsPanel?.Fill(wanted);
        foreach (Fableland.Data.VinePlant plant in Fableland.Data.HauntedVineFamily.Plants)
            Expect(lib.GearOf("kh." + FeedbackIds.FromTypeName(plant.Id)) != null, $"the {plant.Name}'s tile is in the library with a ⚙ (kh.{FeedbackIds.FromTypeName(plant.Id)})");
        await Shot("library_gear_vine");
        _editor.ObstacleSettingsPanel?.Apply();
        await Frames(1);
        PlacedObject vine = Fableland.MapCreation.Editor.Tools.ObjectTool.PlaceKind(_state, "kh.haunted_vine", new Vector2(20f * MapGrid.PixelsPerCell, 10f * MapGrid.PixelsPerCell));
        Fableland.Data.ObstacleSpec got = vine == null ? null : ObstacleSettings.Of(vine, Kind("kh.haunted_vine"));
        Expect(got != null && got.Direction == wanted.Direction && got.LengthM == 7f && got.ThicknessM == 2f && got.Speed == wanted.Speed && got.Grown
               && vine.Geometry?.Size?[0] == 7f * MapGrid.PixelsPerCell,
            $"a vine placed after its ⚙ has those settings and their shape ({got?.Direction} {got?.LengthM} m)");
        _editor.CloseObstacleSettings();   // an open dialog would take the keys below
        _state.Commands.Undo();
        _state.KindSettings.Clear();
        await Frames(1);
        lib.SelectRealm("vk");
        lib.SelectPlace(ObjectLibrary.AllKey);
        await Frames(1);

        // The tiles place: the realm's tile kinds and its rule zones; ⚙ on a tile kind paints its area.
        lib.SelectPlace(ObjectLibrary.TilesKey);
        await Frames(1);
        Expect(lib.GearOf("platform.bench") != null, "a tile kind's tile has a ⚙ (its effect area)");
        Expect(lib.Configure(Kind("platform.bench")) && _editor.EffectPainterFor == "platform.bench", "a tile kind's ⚙ opens its effect-area painter");
        await Shot("library_gear_tile");
        _editor.CloseEffectPainter();   // an open dialog would take the keys below
        await Frames(1);

        // A tile kind goes to the brush, as a chip of the old palette did.
        Button bench = lib.TileOf("platform.bench");
        bench?.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Expect(_state.BrushDefId == "platform.bench" && _state.ActiveTool == EditorState.EditorTool.Paint && bench?.ButtonPressed == true,
            $"a click on a tile kind gives it to the brush ({_state.BrushDefId}, {_state.ActiveTool})");
        Expect(_editor.TilesShown, "with the brush in hand the library stays on the tiles");
        Expect(lib.ArmTile(TileRegistry.TryGet("rule.cloudZone", out TileDef zone) ? zone : null) && _state.BrushDefId == "rule.cloudZone",
            "the tiles place gives the rule zone (the Cloud Zone) to the brush");
        await Key(Godot.Key.O);
        await Frames(1);
        Expect(lib.Place?.Kind != LibraryPlaceKind.Tiles, "back in the Objects mode the library returns to the place it was on");

        // A tile kind's ⚙ reaches its copies placed as objects (they kept the old shape until restart).
        const string tileId = "platform.wood";
        Vector2 a = _view.WorldToScreen(new Vector2(Units.Px(30f), Units.Px(8f))), b = _view.WorldToScreen(new Vector2(Units.Px(34f), Units.Px(8f)));
        PlacedObject one = _view.DropKind(tileId, a), two = _view.DropKind(tileId, b);
        await Frames(1);
        float Width(PlacedObject o)
        {
            ObjectKindRegistry.TryGet(tileId, out ObjectKind k);
            var (minX, _, maxX, _) = MapGeometry.Bounds(ObjectPlacement.WorldColliders(o, k, null).ConvertAll(c => c.Collider).SelectMany(c => c.Outline()));
            return maxX - minX;
        }
        float before = one == null ? 0f : Width(one);
        var corner = new int[4];
        corner[0] = 1;   // one sub-cell of the first footprint cell
        _editor.SaveTileCollision(tileId, corner);
        await Frames(1);
        float afterOne = one == null ? 0f : Width(one), afterTwo = two == null ? 0f : Width(two);
        Expect(one != null && two != null && before > afterOne + 1f && Math.Abs(afterOne - afterTwo) < 0.01f,
            $"a tile kind's new collision reaches every copy placed as an object (width {before:0} px → {afterOne:0} and {afterTwo:0} px)");
        _editor.SaveTileCollision(tileId, null);
        _state.Commands.Undo();
        _state.Commands.Undo();
        _state.RaiseStateChanged();

        // No Move tool: with the Marquee, a drag that starts on the selected tiles moves them.
        if (TileRegistry.TryGet("platform.bench", out TileDef benchDef))
        {
            lib.SelectPlace(ObjectLibrary.TilesKey);
            lib.ArmTile(benchDef);
            Vector2 cellAt(int x, int y) => new((x + 0.5f) * MapGrid.PixelsPerCell, (y + 0.5f) * MapGrid.PixelsPerCell);
            int depth0 = UndoDepth();
            await Click(cellAt(26, 6));
            PlacedTile painted = _state.CurrentLayer.Tiles.Find(t => t.DefId == benchDef.Id && t.X == 26 && t.Y == 6);
            await Key(Godot.Key.M);
            await Drag(cellAt(25, 5), cellAt(26 + benchDef.FootprintW, 6 + benchDef.FootprintH));
            int selected = _state.Selection.Count;
            await Drag(cellAt(26, 6), cellAt(29, 4));
            PlacedTile moved = _state.CurrentLayer.Tiles.Find(t => t.DefId == benchDef.Id && t.X == 29 && t.Y == 4);
            Expect(painted != null && selected >= 1 && moved != null && UndoDepth() == depth0 + 2 && _state.ActiveTool == EditorState.EditorTool.Marquee,
                $"with the Marquee a drag that starts on the selection moves it, one undo step (painted {painted != null}, selected {selected}, moved {moved != null})");
            await Shot("selection_moved");
            while (UndoDepth() > depth0) _state.Commands.Undo();
            _state.Selection.Clear();
            await Key(Godot.Key.O);
        }
        // The Eraser and the Eyedropper see objects too (they had seen only tiles): a crate dropped in
        // the open is picked up by the Eyedropper and erased by the Eraser in one undo step.
        Vector2 crateAt = _view.WorldToScreen(new Vector2(Units.Px(40f), Units.Px(10f)));
        PlacedObject crate = _view.DropKind("vk.crate_stack", crateAt);
        await Frames(1);
        Expect(crate != null, "a crate is dropped in the open for the eraser");
        if (crate != null)
        {
            Vector2 middle = new(crate.X, crate.Y - Units.Px(0.8f));
            int depth1 = UndoDepth(), count1 = _state.CurrentLayer.Objects.Count;
            await Key(Godot.Key.I);
            _state.ObjectBrushKind = null;
            await Click(middle);
            Expect(_state.ObjectBrushKind == "vk.crate_stack" && _state.ActiveTool == EditorState.EditorTool.Objects,
                $"the Eyedropper on an object picks its kind up for the Objects tool ({_state.ObjectBrushKind}, {_state.ActiveTool})");
            _state.ObjectBrushKind = null;
            await Key(Godot.Key.E);
            await Click(middle);
            Expect(_state.CurrentLayer.Objects.Count == count1 - 1 && Obj(crate.Id) == null && UndoDepth() == depth1 + 1,
                $"the Eraser on an object erases it, one undo step ({count1} → {_state.CurrentLayer.Objects.Count} objects)");
            _state.Commands.Undo();
            Expect(Obj(crate.Id) != null, "undo brings the erased object back");
            _state.Commands.Undo();   // the drop
            await Key(Godot.Key.O);
        }
        lib.SelectPlace(ObjectLibrary.AllKey);
        _state.ObjectBrushKind = null;
        _state.RaiseStateChanged();
    }

    private static ObjectKind Kind(string id) => ObjectKindRegistry.TryGet(id, out ObjectKind k) ? k : null;

    // ---------------------------------------------------------------- driving

    private static T FindChild<T>(Node root) where T : class
    {
        if (root is T t) return t;
        foreach (Node child in root.GetChildren())
            if (FindChild<T>(child) is T found) return found;
        return null;
    }

    private void CenterOn(Vector2 world) => _view.CenterOn(world);

    /// <summary>The object with this id on the battlefield now (an undo step swaps in copies).</summary>
    private PlacedObject Obj(string id) => _state.CurrentLayer?.Objects?.Find(o => o.Id == id);

    // Mouse events go straight to the canvas's own input handler, in its local pixels: in a
    // headless run Godot does not route synthetic mouse events through the root window's GUI
    // (keys it does), and the hit-testing of a full-window canvas is not what is under test.
    private async Task Click(Vector2 world)
    {
        Vector2 at = _view.WorldToScreen(world);
        bool shift = Input.IsKeyPressed(Godot.Key.Shift);
        Mouse(new InputEventMouseMotion { Position = at });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, ButtonMask = MouseButtonMask.Left, ShiftPressed = shift });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, ShiftPressed = shift });
        await Frames(1);
    }

    private Task Drag(Vector2 fromWorld, Vector2 toWorld, string shot = null) =>
        DragScreen(_view.WorldToScreen(fromWorld), _view.WorldToScreen(toWorld), shot);

    private async Task DragScreen(Vector2 a, Vector2 b, string shot = null)
    {
        bool shift = Input.IsKeyPressed(Godot.Key.Shift);
        Mouse(new InputEventMouseMotion { Position = a });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = a, ButtonMask = MouseButtonMask.Left, ShiftPressed = shift });
        for (int i = 1; i <= 8; i++)
            Mouse(new InputEventMouseMotion { Position = a.Lerp(b, i / 8f), ButtonMask = MouseButtonMask.Left, Relative = (b - a) / 8f });
        await Frames(1);
        if (shot != null) await Shot(shot);
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = b, ShiftPressed = shift });
        await Frames(1);
    }

    private void Mouse(InputEvent e) => _view._GuiInput(e);

    private async Task Key(Godot.Key key, bool shift = false, bool ctrl = false)
    {
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, ShiftPressed = shift, CtrlPressed = ctrl });
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false, ShiftPressed = shift, CtrlPressed = ctrl });
        await Frames(1);
    }

    private async Task Hold(Godot.Key key, bool down)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        await Frames(1);
    }

    /// <summary>Keys go through the Input singleton, as the OS would deliver them.</summary>
    private void Push(InputEvent e) => Input.ParseInputEvent(e);

    private string One() => _state.ObjectSelection.Count == 1 ? new List<string>(_state.ObjectSelection)[0] : null;

    private int UndoDepth() => _state.Commands.UndoDepth;

    private static bool ObjectsSame(MapDocument a, MapDocument b)
    {
        string Json(MapDocument d) => System.Text.Json.JsonSerializer.Serialize(MapDocumentQueries.Battlefield(d)?.Objects ?? new List<PlacedObject>());
        return Json(a) == Json(b);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        if (_shots == null) return;
        _view.QueueRedraw();
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_shots, $"{++_shotIndex:00}_{name}.png");
        image?.SavePng(file);
    }
}
