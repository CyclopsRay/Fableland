using System;
using Godot;

namespace Fableland.UI;

/// <summary>
/// Reusable pause overlay for map and arena. It processes while the tree is paused so Escape,
/// Continue, Settings, and Save &amp; Quit remain responsive. State changes stay in the caller.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    private Func<bool> _saveAndQuit;
    private Label _status;
    private string _quitText = "Save & Quit";
    private string _quitNote;

    /// <summary>What the quit button says, and the line under it ("" when none): read-only, for checks.</summary>
    public string QuitText => _quitText;
    public string QuitNote => _quitNote ?? "";

    /// <summary>Opens the pause menu over <paramref name="owner"/>'s scene. <paramref name="quitText"/>
    /// and <paramref name="quitNote"/> say what quitting does here when it is not a plain Save &amp; Quit:
    /// a fight whose goal has not resolved is not saved (NODES.gdd §7.5).</summary>
    public static void Open(Node owner, Func<bool> saveAndQuit, string quitText = null, string quitNote = null)
    {
        if (owner == null || owner.GetTree().Paused) return;
        var menu = new PauseMenu { Name = "PauseMenu", _saveAndQuit = saveAndQuit, _quitNote = quitNote };
        if (!string.IsNullOrWhiteSpace(quitText)) menu._quitText = quitText;
        owner.AddChild(menu);
        owner.GetTree().Paused = true;
        CueBus.EmitAt(CueOwners.Ui, "pause.open", Vector2.Zero);     // ui/pause.open: the game is paused
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 100;

        var dim = new ColorRect
        {
            Color = new Color(0.02f, 0.03f, 0.07f, 0.78f),
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        AddChild(dim);

        var center = new CenterContainer
        {
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(320f, 0f) };
        center.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);
        panel.AddChild(box);

        var title = new Label
        {
            Text = "PAUSED",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 28);
        box.AddChild(title);
        box.AddChild(MakeButton("Continue", Close));
        box.AddChild(MakeButton("Controls", ShowControls));
        box.AddChild(MakeButton("Settings", ShowSettings));
        box.AddChild(MakeButton(_quitText, SaveAndQuit));
        if (!string.IsNullOrWhiteSpace(_quitNote))
        {
            var note = new Label
            {
                Name = "QuitNote",
                Text = _quitNote,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(300f, 0f),
            };
            note.AddThemeFontSizeOverride("font_size", 13);
            note.AddThemeColorOverride("font_color", new Color(0.86f, 0.82f, 0.70f));
            box.AddChild(note);
        }
        _status = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Visible = false,
        };
        box.AddChild(_status);
        UiCues.Attach(this);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("pause") && !@event.IsEcho())
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    private static Button MakeButton(string text, Action pressed)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0f, 50f) };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>What every key does, from the InputMap (audit v0.11.1 #1).</summary>
    private void ShowControls()
    {
        var dialog = new AcceptDialog
        {
            Title = "Controls",
            DialogText = ControlsCard.Text(),
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(dialog);
        dialog.Confirmed += dialog.QueueFree;
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered();
    }

    /// <summary>The Settings screen: comfort and volume, saved when it closes (audit v0.11.1 #20).</summary>
    private void ShowSettings() => SettingsDialog.Open(this);

    private void SaveAndQuit()
    {
        if (_saveAndQuit?.Invoke() == true)
        {
            Close(unpause: false);
            return;
        }
        _status.Text = "Could not save. Your run is still paused.";
        _status.Visible = true;
    }

    private void Close() => Close(unpause: true);

    private void Close(bool unpause)
    {
        if (unpause && GetTree() != null) GetTree().Paused = false;
        CueBus.EmitAt(CueOwners.Ui, "pause.close", Vector2.Zero);    // ui/pause.close: the pause menu is gone
        QueueFree();
    }
}
