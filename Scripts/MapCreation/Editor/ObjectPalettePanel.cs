namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §10 — the object palette, in the bottom dock while the Objects tool is active
/// (the tile palette steps aside): object kinds by realm and category, thumbnails from their art,
/// a search over names, ids and tags, and the snap step. Clicking a chip arms that kind for
/// placing (click it again, or press Esc, to put it down). "Tile kinds" adds the tile-kind
/// adapters of the chosen realm (§12), so old art can be placed freely too.
/// </summary>
public sealed class ObjectPalettePanel
{
    private readonly EditorState _state;
    private readonly Control _container;
    private readonly Action<ObjectKind> _openStudio;
    private readonly Dictionary<string, Button> _chips = new();
    private HBoxContainer _root;
    private HBoxContainer _strip;
    private OptionButton _realm;
    private LineEdit _search;
    private CheckBox _tiles;
    private Button _snap;
    private readonly List<string> _realmIds = new();
    private Button _play;
    private HSlider _scrub;
    private MotionPreviewClock _clock;

    public ObjectPalettePanel(EditorState state, Control container, Action<ObjectKind> openStudio)
    {
        _state = state;
        _container = container;
        _openStudio = openStudio;
        Build();
        _state.StateChanged += Refresh;
    }

    private void Build()
    {
        _root = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
        _root.AddThemeConstantOverride("separation", 8);
        _container.AddChild(_root);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(150f, 0f) };
        _root.AddChild(side);
        _realm = new OptionButton();
        _realm.AddItem("All realms");
        _realmIds.Add(null);
        var realms = new SortedSet<string>(StringComparer.Ordinal);
        foreach (ObjectKind k in ObjectKindRegistry.FileKinds) realms.Add(k.Realm);
        foreach (TileDef def in TileRegistry.All) realms.Add(def.TileSet);
        foreach (string r in realms) { _realm.AddItem(r); _realmIds.Add(r); }
        _realm.ItemSelected += _ => Rebuild();
        side.AddChild(_realm);
        _search = new LineEdit { PlaceholderText = "search name / tag" };
        _search.TextChanged += _ => Rebuild();
        side.AddChild(_search);
        var row = new HBoxContainer();
        _tiles = new CheckBox { Text = "Tile kinds" };
        _tiles.Toggled += _ => Rebuild();
        row.AddChild(_tiles);
        _snap = new Button { TooltipText = "Snap step (cycles): off · 1 px · ¼ m · ½ m · 1 m" };
        _snap.Pressed += () =>
        {
            _state.ObjectSnapIndex = (_state.ObjectSnapIndex + 1) % ObjectEditing.SnapSteps.Length;
            _state.RaiseStateChanged();
        };
        row.AddChild(_snap);
        side.AddChild(row);
        var studio = new Button { Text = "⚙ Collider studio", TooltipText = "Draw the colliders of the armed kind (or of the selected object's kind) — MapObjects.gdd §11" };
        studio.Pressed += () =>
        {
            string id = _state.ObjectBrushKind;
            if (id == null && _state.SelectedObjects() is { Count: 1 } one) id = one[0].Kind;
            if (id != null && ObjectKindRegistry.TryGet(id, out ObjectKind kind)) _openStudio?.Invoke(kind);
        };
        side.AddChild(studio);

        // The motion preview (§10): scrub fight time, or play it, to see every motion on the map.
        var motionRow = new HBoxContainer();
        _play = new Button { Text = "▶", TooltipText = "Play the map's motion (a click on the canvas stops it at rest)", ToggleMode = true };
        _play.Toggled += on => { _state.MotionPlaying = on; _state.RaiseStateChanged(); };
        motionRow.AddChild(_play);
        _scrub = new HSlider { MinValue = 0, MaxValue = 60, Step = 0.05, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = "fight time, s" };
        _scrub.ValueChanged += v => { _state.MotionTime = v; _state.RaiseStateChanged(); };
        motionRow.AddChild(_scrub);
        side.AddChild(motionRow);
        _clock = new MotionPreviewClock { State = _state };
        _root.AddChild(_clock);

        _root.AddChild(new VSeparator());
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _root.AddChild(scroll);
        _strip = new HBoxContainer();
        _strip.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_strip);
        Rebuild();
    }

    /// <summary>Rebuilds the chips (after the studio saved a kind).</summary>
    public void Reload() => Rebuild();

    /// <summary>Shows this palette (hiding the tile palette beside it) or the other way round.</summary>
    public void SetActive(bool active)
    {
        foreach (Node child in _container.GetChildren())
            if (child is Control c) c.Visible = active ? c == _root : c != _root;
        if (active && !_tiles.ButtonPressed && _realm.Selected == 0) SelectRealmOfMap();
    }

    private void SelectRealmOfMap()
    {
        string world = _state.Document?.Worlds is { Count: > 0 } w ? w[0] : _state.Document?.World;
        string set = string.IsNullOrEmpty(world) ? null : TileSets.ForWorldAbbr(world.Trim());
        int at = set == null ? -1 : _realmIds.IndexOf(set);
        if (at > 0) { _realm.Select(at); Rebuild(); }
    }

    private void Rebuild()
    {
        foreach (Node child in _strip.GetChildren()) child.QueueFree();
        _chips.Clear();
        string realm = _realmIds[Math.Max(0, _realm.Selected)];
        string query = _search.Text?.Trim().ToLowerInvariant() ?? "";

        var kinds = new List<ObjectKind>();
        foreach (ObjectKind k in ObjectKindRegistry.FileKinds)
            if ((realm == null || k.Realm == realm || k.Realm == "core") && Matches(k, query)) kinds.Add(k);
        if (_tiles.ButtonPressed)
            foreach (TileDef def in TileRegistry.All)
            {
                if (def.Category == TileCategory.Rule || (realm != null && def.TileSet != realm)) continue;
                if (ObjectKindRegistry.TryGet(def.Id, out ObjectKind adapter) && adapter.IsAdapter && Matches(adapter, query)) kinds.Add(adapter);
            }

        string lastGroup = null;
        HBoxContainer row = null;
        foreach (ObjectKind k in kinds)
        {
            string group = (k.IsAdapter ? "tile · " : "") + k.Category;
            if (group != lastGroup)
            {
                lastGroup = group;
                var box = new VBoxContainer();
                box.AddChild(new Label { Text = $"{k.Realm} · {group}", MouseFilter = Control.MouseFilterEnum.Ignore });
                row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 4);
                box.AddChild(row);
                _strip.AddChild(box);
            }
            row.AddChild(Chip(k));
        }
        Refresh();
    }

    private static bool Matches(ObjectKind k, string query)
    {
        if (string.IsNullOrEmpty(query)) return true;
        if (k.Id.ToLowerInvariant().Contains(query) || (k.DisplayName ?? "").ToLowerInvariant().Contains(query)) return true;
        if (k.Tags != null) foreach (string t in k.Tags) if (t.ToLowerInvariant().Contains(query)) return true;
        foreach (ColliderDef c in k.Colliders)
            if (c?.Tags != null) foreach (string t in c.Tags) if (t.ToLowerInvariant().Contains(query)) return true;
        return false;
    }

    private Button Chip(ObjectKind kind)
    {
        var chip = new Button
        {
            ToggleMode = true,
            CustomMinimumSize = new Vector2(78f, 74f),
            TooltipText = $"{kind.DisplayName}\n{kind.Id}" + (kind.Tags is { Count: > 0 } ? "\ntags: " + string.Join(", ", kind.Tags) : ""),
            ClipText = true,
        };
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        chip.AddChild(box);
        Control thumb = Thumbnail(kind);
        thumb.MouseFilter = Control.MouseFilterEnum.Ignore;
        box.AddChild(thumb);
        box.AddChild(new Label
        {
            Text = kind.DisplayName,
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(74f, 0f),
        });
        chip.Pressed += () =>
        {
            _state.ObjectBrushKind = _state.ObjectBrushKind == kind.Id ? null : kind.Id;
            _state.ActiveTool = EditorState.EditorTool.Objects;
            _state.RaiseStateChanged();
        };
        _chips[kind.Id] = chip;
        return chip;
    }

    /// <summary>The kind's art (its first frame, or its tile's sprite), or a swatch in the role
    /// colour of its first collider for a greybox, or a letter for a marker.</summary>
    private static Control Thumbnail(ObjectKind kind)
    {
        string sprite = kind.IsAdapter ? kind.AdapterTile.SpriteSlot : kind.Art?.Sprite;
        if (!string.IsNullOrWhiteSpace(sprite) && ResourceLoader.Load<Texture2D>(sprite) is Texture2D texture)
        {
            Texture2D shown = texture;
            int frames = kind.Art?.FrameCount ?? 1;
            if (frames > 1)
                shown = new AtlasTexture { Atlas = texture, Region = new Rect2(0f, 0f, texture.GetWidth() / (float)frames, texture.GetHeight()) };
            return new TextureRect
            {
                Texture = shown,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(74f, 46f),
            };
        }
        if (kind.IsMarker)
            return new Label
            {
                Text = kind.Marker.ToUpperInvariant(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CustomMinimumSize = new Vector2(74f, 46f),
            };
        Color color = new("D8D2C4");
        ObjectGeometry g = ObjectKindRegistry.GeometryOf(kind);
        if (g != null && g.Colliders.Count > 0) color = Runtime.MapObjectArt.RoleColor(g.Colliders[0]);
        return new ColorRect { Color = color, CustomMinimumSize = new Vector2(74f, 46f) };
    }

    private void Refresh()
    {
        if (_snap != null) _snap.Text = "Snap " + ObjectEditing.SnapNames[_state.ObjectSnapIndex];
        if (_play != null) _play.SetPressedNoSignal(_state.MotionPlaying);
        if (_scrub != null) _scrub.SetValueNoSignal(_state.MotionTime % 60.0);
        foreach ((string id, Button chip) in _chips)
            if (GodotObject.IsInstanceValid(chip)) chip.SetPressedNoSignal(id == _state.ObjectBrushKind);
    }
}

/// <summary>Advances the motion preview's time while Play is on and redraws the canvas.</summary>
public partial class MotionPreviewClock : Node
{
    public EditorState State;

    public override void _Process(double delta)
    {
        if (State == null || !State.MotionPlaying) return;
        State.MotionTime += delta;
        State.RaiseStateChanged();
    }
}
