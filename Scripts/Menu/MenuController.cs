using Godot;
using Fableland.Map;
using Fableland.Run;

/// <summary>
/// Title menu. Play opens the three persistent run slots: an empty slot starts a fresh seeded
/// run, while an occupied one resumes its checkpoint. File details remain behind RunState.
/// </summary>
public partial class MenuController : Control
{
    private Control _mainChoices;
    private Label _note;
    private Tween _noteTween;

    /// <summary>What the Practice icon does: open the practice list — battles ready to fight or to open
    /// in the editor page (Docs/TestingMode.gdd §5.1), where nothing is saved to a run. A seam: a
    /// check that is itself the current scene counts the call instead of leaving for another scene.</summary>
    public System.Action OpenPractice { get; set; }

    private Control _slotPanel;
    private Label _slotStatus;
    private readonly Button[] _slotButtons = new Button[SaveGameService.SlotCount];

    public override void _Ready()
    {
        Fableland.Run.SettingsStore.EnsureLoaded();
        // The title page (Docs/MainPage.gdd): the typhoon, zone 6, continues the last run;
        // Pomegraknight's realm, zone 5, opens the save slots (until the save book); zones 1–4
        // only answer the hover for now. The page goes quiet while the slots are up.
        var page = GetNode<Fableland.Menu.MainPage>("Page");
        page.ZonePressed += OnZonePressed;
        page.Blocker = GetNode<Control>("Center/SlotPanel");
        _mainChoices = GetNode<Control>("Chrome");
        _note = GetNode<Label>("Chrome/Note");
        var mapCreation = GetNode<Button>("Chrome/Icons/MapCreationButton");
        mapCreation.Pressed += OnMapCreation;
        // The map editor is a tool for whoever builds the game: an exported release hides it
        // (audit v0.11.1 #4). Running from the editor is a debug build, so it stays there.
        mapCreation.Visible = OS.IsDebugBuild();
        // Settings bottom left and Quit bottom right (audit v0.11.1 #20: the title had no Quit).
        // Credits and trophy have no screens yet. The dictionary opens its reader, in a placeholder
        // look (Docs/Dictionary.gdd §5, v0.16). Practice opens the practice list (the owner,
        // 2026-12-13: "where is our practice mode? I don't see the icon" — "Yes, add it"; and "instead
        // of directly go to the editor page, now first is a list of preset battles"). TEST under DBG
        // opens the same list.
        OpenPractice ??= () => GetTree().ChangeSceneToFile(RunState.PracticeScenePath);
        GetNode<Button>("Chrome/Icons/PracticeButton").Pressed += () => OpenPractice?.Invoke();
        GetNode<Button>("Chrome/Icons/SettingsButton").Pressed += () => Fableland.UI.SettingsDialog.Open(this);
        GetNode<Button>("Chrome/QuitButton").Pressed += () => GetTree().Quit();
        foreach (string name in new[] { "Credits", "Trophy" })
            GetNode<Button>($"Chrome/Icons/{name}Button").Pressed += () => ShowNote($"{name}: not built yet");
        GetNode<Button>("Chrome/Icons/DictionaryButton").Pressed += () => Fableland.UI.DictionaryScreen.Open(this);
        _slotPanel = GetNode<Control>("Center/SlotPanel");
        _slotStatus = GetNode<Label>("Center/SlotPanel/Status");
        _slotPanel.Visible = false;
        for (int i = 0; i < _slotButtons.Length; i++)
        {
            int slot = i;
            _slotButtons[i] = GetNode<Button>($"Center/SlotPanel/Slot{slot + 1}");
            _slotButtons[i].Pressed += () => SelectSlot(slot);
        }
        GetNode<Button>("Center/SlotPanel/BackButton").Pressed += HideSaveSlots;

        // flow/menu.enter: the title screen is up. ui/hover · press · back come from every button.
        Fableland.UI.UiCues.MarkBack(GetNode<Button>("Center/SlotPanel/BackButton"));
        Fableland.UI.UiCues.Attach(this);
        CueBus.EmitAt(CueOwners.Flow, "menu.enter", Vector2.Zero);
    }

    private void OnMapCreation()
    {
        GetTree().ChangeSceneToFile("res://Scenes/MapCreation/MapBrowser.tscn");
    }

    private void ShowSaveSlots()
    {
        _mainChoices.Visible = false;
        _slotPanel.Visible = true;
        _slotStatus.Visible = false;
        RefreshSlots();
    }

    private void HideSaveSlots()
    {
        _slotPanel.Visible = false;
        _mainChoices.Visible = true;
    }

    private void RefreshSlots()
    {
        SaveSlotInfo[] slots = RunState.Instance?.GetSaveSlots();
        for (int i = 0; i < _slotButtons.Length; i++)
        {
            SaveSlotInfo info = slots != null && i < slots.Length
                ? slots[i] : new SaveSlotInfo(i, false, "Empty");
            _slotButtons[i].Text = info.Occupied
                ? $"Slot {i + 1}\n{info.Summary}"
                : $"Slot {i + 1}\nNew Game";
        }
    }

    private void SelectSlot(int slot)
    {
        RunState run = RunState.Instance;
        if (run == null) { ShowSlotError("Run system is unavailable."); return; }

        SaveSlotInfo info = SaveGameService.GetSlotInfo(slot);
        // A corrupt or newer-version file is neither an empty slot nor a safe candidate for
        // overwrite. Keep it intact and surface the loader's diagnostic instead.
        if (!string.IsNullOrEmpty(info.Error))
        {
            ShowSlotError(info.Error);
            return;
        }
        string loadError;
        bool success;
        if (info.Occupied)
            success = run.TryLoadRunFromSlot(slot, out loadError);
        else
            success = run.StartNewRunInSlot(slot, DetRandom.NewSeed(), out loadError);
        if (!success)
        {
            ShowSlotError(loadError);
            RefreshSlots();
            return;
        }
        run.ResumeLoadedRun();
    }

    private void ShowSlotError(string text)
    {
        _slotStatus.Text = string.IsNullOrWhiteSpace(text) ? "Unable to use that slot." : text;
        _slotStatus.Visible = true;
    }

    private void OnZonePressed(int zone)
    {
        if (zone == Fableland.Menu.MainPage.Typhoon) ContinueLastRun();
        else if (zone == PomegraknightZone) Fableland.Menu.SaveBook.Open(this);   // the save book (Docs/MainPage.gdd §5b)
        else return;                                   // zones 1–4: hover only (the owner, brief 9)
        CueBus.EmitAt(CueOwners.Ui, "press", GetGlobalMousePosition(), size: 96f);
    }

    private const int PomegraknightZone = 5;

    /// <summary>Zone 6: continue the last run — the save written last. With nothing to continue,
    /// or a last save that will not load, the save book opens (the owner, 2026-11-30: "Yes, the
    /// book"): on its first page, where the quill starts a new game, or on that save's page, which
    /// shows it smudged.</summary>
    private void ContinueLastRun()
    {
        RunState run = RunState.Instance;
        if (run == null)
        {
            ShowSaveSlots();
            ShowSlotError("Run system is unavailable.");
            return;
        }
        int slot = SaveGameService.LastWrittenSlot();
        if (slot >= 0 && run.TryLoadRunFromSlot(slot, out _))
        {
            run.ResumeLoadedRun();
            return;
        }
        Fableland.Menu.SaveBook.Open(this, Mathf.Max(slot, 0));
    }

    /// <summary>A line above the icons for a moment — for the icons whose screens do not exist yet.</summary>
    private void ShowNote(string text)
    {
        _note.Text = text;
        _noteTween?.Kill();
        _note.Modulate = Colors.White;
        _noteTween = CreateTween();
        _noteTween.TweenInterval(1.6);
        _noteTween.TweenProperty(_note, "modulate:a", 0.0, 0.6);
    }
}
