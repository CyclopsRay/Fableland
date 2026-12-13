namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.MapCreation.Data;

/// <summary>
/// A haunted vine's ⚙ (KingdomOfHorror.gdd §7.2): direction, length, thickness, speed and grown; it says
/// which plant of the vine's family the length makes (§5.2a: the bush, the briar, the vine, the great vine). With
/// copies of the kind selected it sets them (one undo step); with none, it sets what the next copy
/// placed gets (<see cref="EditorState.KindSettings"/>). The library's ⚙ on the kind's tile opens it.
/// </summary>
public partial class ObstacleSettingsDialog : AcceptDialog
{
    private EditorState _state;
    private ObjectKind _kind;
    private OptionButton _direction, _speed;
    private SpinBox _length, _thickness;
    private CheckBox _grown;
    private Label _target, _plant;

    public ObstacleSettingsDialog() { }

    /// <summary>The kind it is open for (the checks).</summary>
    public string KindId => _kind?.Id;

    public void Build(EditorState state)
    {
        _state = state;
        Title = "Settings";
        OkButtonText = "Apply";
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);
        _target = new Label();
        box.AddChild(_target);
        GridContainer grid = new() { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 10);
        box.AddChild(grid);
        void Row(string name, Control field)
        {
            grid.AddChild(new Label { Text = name });
            field.CustomMinimumSize = new Vector2(150f, 0f);
            grid.AddChild(field);
        }
        _direction = new OptionButton();
        foreach (GrowDirection d in new[] { GrowDirection.Up, GrowDirection.Down, GrowDirection.Left, GrowDirection.Right })
            _direction.AddItem(d.ToString(), (int)d);
        Row("Direction", _direction);
        _length = new SpinBox { MinValue = HauntedVineFamily.MinLengthM, MaxValue = HauntedVineFamily.MaxLengthM, Step = 0.5, Suffix = "m" };
        Row("Length", _length);
        // The length decides which plant of the family it is (KingdomOfHorror.gdd §5.2a).
        _plant = new Label();
        Row("It is a", _plant);
        _length.ValueChanged += _ => ShowPlant();
        _thickness = new SpinBox { MinValue = HauntedVineFamily.MinThicknessM, MaxValue = HauntedVineFamily.MaxThicknessM, Step = 0.5, Suffix = "m" };
        Row("Thickness", _thickness);
        _speed = new OptionButton();
        foreach (GrowthSpeed s in new[] { GrowthSpeed.Slow, GrowthSpeed.Medium, GrowthSpeed.Fast })
            _speed.AddItem(s.ToString(), (int)s);
        Row("Speed", _speed);
        _grown = new CheckBox { Text = "when the fight opens" };
        Row("Grown", _grown);
        Confirmed += Apply;
    }

    /// <summary>Shows it for <paramref name="kind"/>, filled from the selected copy, else the brush.</summary>
    public void OpenFor(ObjectKind kind)
    {
        _kind = kind;
        List<PlacedObject> copies = Copies();
        ObstacleSpec spec = copies.Count > 0 ? ObstacleSettings.Of(copies[0], kind)
            : _state.KindSettings.TryGetValue(kind.Id, out Dictionary<string, string> brush) ? ObstacleSpec.FromProps(brush, ObstacleSettings.Defaults(kind))
            : ObstacleSettings.Defaults(kind);
        Title = $"{kind.DisplayName} — settings";
        _target.Text = copies.Count > 0 ? $"For the {copies.Count} selected {(copies.Count == 1 ? "copy" : "copies")}" : "For the next copies you place";
        Fill(ObstacleSettings.Clamp(spec));
        PopupCentered();
    }

    /// <summary>The fields' settings.</summary>
    public ObstacleSpec Current => new()
    {
        Direction = (GrowDirection)_direction.GetSelectedId(),
        LengthM = (float)_length.Value,
        ThicknessM = (float)_thickness.Value,
        Speed = (GrowthSpeed)_speed.GetSelectedId(),
        Grown = _grown.ButtonPressed,
    };

    /// <summary>Fills the fields (the checks set them so, then <see cref="Apply"/>).</summary>
    public void Fill(ObstacleSpec spec)
    {
        _direction.Select(_direction.GetItemIndex((int)spec.Direction));
        _length.Value = spec.LengthM;
        _thickness.Value = spec.ThicknessM;
        _speed.Select(_speed.GetItemIndex((int)spec.Speed));
        _grown.ButtonPressed = spec.Grown;
        ShowPlant();
    }

    /// <summary>The plant the length on show makes (the checks read it).</summary>
    public string PlantShown => _plant?.Text;

    private void ShowPlant()
    {
        if (_plant == null || _length == null) return;
        VinePlant plant = HauntedVineFamily.For((float)_length.Value);
        ObstacleBodyNumbers body = plant.Numbers.Body;
        _plant.Text = $"{plant.Name} ({body.MinLengthM:0.#}–{body.MaxLengthM:0.#} m)";
    }

    /// <summary>Apply: to the selected copies of the kind, else to the brush.</summary>
    public void Apply()
    {
        if (_kind == null || _state == null) return;
        ObstacleSpec spec = ObstacleSettings.Clamp(Current);
        if (Copies().Count > 0)
        {
            string kindId = _kind.Id;
            ObjectActions.Edit(_state, $"{_kind.DisplayName} settings", (_, sel) =>
            {
                foreach (PlacedObject o in sel)
                    if (o.Kind == kindId) ObstacleSettings.Apply(o, spec);
            });
        }
        else _state.KindSettings[_kind.Id] = spec.ToProps();
        Hide();
    }

    private List<PlacedObject> Copies()
    {
        var copies = new List<PlacedObject>();
        foreach (PlacedObject o in _state.SelectedObjects())
            if (o.Kind == _kind?.Id) copies.Add(o);
        return copies;
    }
}
