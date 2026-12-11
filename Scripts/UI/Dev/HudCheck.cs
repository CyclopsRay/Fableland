using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Missions;

namespace Fableland.UI.Dev;

/// <summary>
/// The HUD's skill slots, headless (v0.16.11; the owner, 2026-12-04: "each character should have the
/// label for each skills. Right now we cannot see the skill label, and the CD number is also gone").
/// For every protagonist of the roster, on a bare stage with the real HUD:
///   * the Shift and E slots show that protagonist's own skill labels, under their keys;
///   * every label file obeys the owner's rule — black, greys and transparency only, no letters
///     (<see cref="SkillLabels.RuleProblems"/>) — and so does the generic E icon (it had SVG text,
///     which Godot does not draw: a blank disc);
///   * each skill pressed from rest: while the kit reports a cooldown running, its slot shows the
///     seconds left (rounded up) — and across the roster most slots do run one.
/// And the HUD of the owner's 2026-12-12 sketch (Docs/HUD.gdd): the HP ring round the portrait and its chip
/// (the HP just lost stands, then drains), the HP in numbers in debug mode only, the item circle that is
/// always there (the pale picture when nothing is held), the hearts, the realm skin's lookup (realm, then
/// its world's main realm, then the default), the boss bar (face by band, HP out from the middle, shell,
/// Māra's lock, the blow's shake, flinch and sparks, the fade after a defeat) and a layout where nothing
/// covers anything.
/// With <c>-- --shots=/abs/dir</c> in a window it saves the status cluster of each protagonist with
/// both cooldowns running, a strip of all of them (<c>skill_slots.png</c>), and the whole HUD with a boss
/// bar (<c>hud_boss_*.png</c>).
///
///     Godot --headless --path . res://Scenes/Dev/HudCheck.tscn      # exit 0 = clean
/// </summary>
public partial class HudCheck : Node
{
    private const float FloorY = 1200f;
    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private int _checks;
    private string _shots;
    private readonly List<(string Id, Image Cluster)> _clusters = new();
    private readonly List<(string Id, Image Cluster)> _resting = new();

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        if (_shots != null) Directory.CreateDirectory(_shots);
        if (DebugManager.Instance != null) DebugManager.Instance.Visible = false;

        try
        {
            CheckLabelFiles();
            int ran = 0, shown = 0;
            foreach ((string id, string scene) in ProtagonistRoster.Entries)
            {
                (int r, int s) = await CheckFighter(id, scene);
                ran += r;
                shown += s;
            }
            Expect(ran >= 6, $"across the roster only {ran} of {2 * ProtagonistRoster.Entries.Length} skills started a cooldown from rest");
            Expect(shown == ran, $"{ran} cooldowns ran, {shown} showed their seconds on the HUD");
            GD.Print($"  hud      {ProtagonistRoster.Entries.Length} protagonists: their own labels on Shift and E; {shown} of {ran} running cooldowns show their seconds");
            if (_shots != null) SaveStrip();
            CheckSkinRule();
            await CheckStatusAndBossBar();
        }
        catch (Exception e)
        {
            _problems.Add("the HUD check threw: " + e);
        }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0 ? $"HudCheck: OK ({_checks} checks)" : $"HudCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Every protagonist has both labels, and every label obeys the owner's rule.</summary>
    private void CheckLabelFiles()
    {
        foreach ((string id, _) in ProtagonistRoster.Entries)
            foreach (string slot in SkillLabels.Slots)
            {
                List<string> problems = SkillLabels.RuleProblemsOf(id, slot);
                Expect(problems.Count == 0, $"{id} {slot} label: {string.Join("; ", problems)}");
            }
        using Godot.FileAccess e = Godot.FileAccess.Open("res://Assets/Sprites/UI/icon_skill_e.svg", Godot.FileAccess.ModeFlags.Read);
        Expect(e != null && !e.GetAsText().Contains("<text", StringComparison.Ordinal),
            "the generic E icon draws its letter in shapes (Godot draws no SVG text)");
    }

    private async Task<(int Ran, int Shown)> CheckFighter(string id, string scenePath)
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        var floor = new StaticBody2D { Position = new Vector2(0f, FloorY + 100f), CollisionLayer = 0 };
        floor.SetCollisionLayerValue(Units.LayerGround, true);
        floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(8000f, 200f) } });
        stage.AddChild(floor);
        var hud = ResourceLoader.Load<PackedScene>("res://Scenes/Hud.tscn").Instantiate<Hud>();
        stage.AddChild(hud);
        var body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<CharacterController>();
        stage.AddChild(body);
        body.GlobalPosition = new Vector2(0f, FloorY - 80f);
        var pad = new VirtualPad { Aim = new Vector2(400f, FloorY - 80f), Facing = 1f };
        body.UseControls(pad);
        _pads.Add(pad);

        hud.SetPlayer(body);
        hud.SetPortrait(id);
        hud.SetHp(body.CurrentHP, body.MaxHP);   // as GameManager does when it fields the player
        await Ticks(40);

        Expect(hud.SkillLabelPath(1) != null && hud.SkillLabelPath(1) == SkillLabels.Existing(id, "skill1") &&
               hud.SkillLabelPath(2) != null && hud.SkillLabelPath(2) == SkillLabels.Existing(id, "skill2"),
            $"{id}: the skill slots show their own labels ({hud.SkillLabelPath(1)}, {hud.SkillLabelPath(2)})");
        Expect(hud.SkillSlotShown(1) && hud.SkillSlotShown(2), $"{id}: both skill slots are on screen");
        Expect(hud.KeyText(1) == "Shift" && hud.KeyText(2) == "E", $"{id}: the slots name their keys ({hud.KeyText(1)}, {hud.KeyText(2)})");
        if (_shots != null) _resting.Add((id, await Cluster($"hud_{id.Replace(' ', '_')}_rest.png")));

        // E first: a soul (PumpKing) or a winding tape (Pixolotl) cannot use it afterwards.
        int ran = 0, shown = 0;
        var lines = new List<string>();
        foreach ((ControlAction button, int slot) in new[] { (ControlAction.Skill2, 2), (ControlAction.Skill1, 1) })
        {
            pad.Tap(button);
            await Ticks(8);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            (float left, float max) = slot == 1 ? body.ShiftCooldown : body.ESkillCooldown;
            string text = hud.CooldownText(slot);
            if (left > 0.05f && max > 0f)
            {
                ran++;
                bool ok = text == Mathf.CeilToInt(left).ToString() || text == Mathf.CeilToInt(left + 0.02f).ToString();
                if (ok) shown++;
                Expect(ok, $"{id}: skill {slot}'s cooldown runs ({left:0.0} of {max:0.0} s) but its slot shows '{text}'");
                lines.Add($"skill {slot} {left:0.0}/{max:0.0} s shows {text}");
            }
            else lines.Add($"skill {slot} no cooldown from rest");
        }
        GD.Print($"  hud      {id,-14} {string.Join(" · ", lines)}");

        if (_shots != null) _clusters.Add((id, await Cluster($"hud_{id.Replace(' ', '_')}.png")));

        _pads.Remove(pad);
        stage.QueueFree();
        await Ticks(2);
        return (ran, shown);
    }

    // ── The 2026-12-12 HUD ──────────────────────────────────────────────────────────────────

    /// <summary>An item with an icon (the 4-1's reward), for the item circles.</summary>
    private const string RopeId = "yukais_rope";

    /// <summary>Every picture the HUD draws, by name: the default set has each, as an SVG without text.</summary>
    public static readonly string[] SkinNames =
    {
        "heart_full", "heart_empty",
        "hp_ring_track", "hp_ring_hp", "hp_ring_shield", "hp_ring_temp", "hp_ring_chip",
        "boss_bar_track", "boss_bar_hp", "boss_bar_shield", "boss_bar_chip", "boss_bar_lock", "boss_bar_frame",
        "boss_face_ring", "boss_item_ring", "item_ring", "item_empty", "skill_badge",
        "ui_ring_backing", "ui_ult_empty", "ui_ult_fill", "ui_cd_overlay", "icon_shift", "icon_skill_e",
    };

    /// <summary>The skin's rule (the owner: "read the realm's specific UI icons first, if doesn't exist then
    /// use the current default"), asked of made-up files, then of the default set on disk.</summary>
    private void CheckSkinRule()
    {
        string realmHeart = UiSkin.RealmsFolder + "/vk/heart_full.png";
        string mainHeart = UiSkin.RealmsFolder + "/kh/heart_full.webp";
        string rootHeart = UiSkin.Root + "/heart_full.svg";
        var files = new HashSet<string> { realmHeart, mainHeart, rootHeart };
        Func<string, bool> exists = files.Contains;

        var vk = new UiSkin("VK", "vk");
        Expect(vk.Folders.Count == 2 && vk.Folders[0] == UiSkin.RealmsFolder + "/vk" && vk.Folders[1] == UiSkin.Root,
            $"skin: a realm that is its world's main realm looks in its folder (lower case), then the default ({string.Join(", ", vk.Folders)})");
        Expect(UiSkin.Resolve("heart_full", vk.Folders, exists) == realmHeart, "skin: a realm's own heart comes first");
        var hc = new UiSkin("hc", "kh");
        Expect(hc.Folders.Count == 3 && UiSkin.Resolve("heart_full", hc.Folders, exists) == mainHeart,
            $"skin: a realm without its own heart takes its world's main realm's ({UiSkin.Resolve("heart_full", hc.Folders, exists)})");
        var ln = new UiSkin("ln", "ln");
        Expect(UiSkin.Resolve("heart_full", ln.Folders, exists) == rootHeart, "skin: a realm that draws nothing takes the default");
        Expect(UiSkin.Resolve("no_such_picture", hc.Folders, exists) == null, "skin: a name no folder has is null, not a guess");

        int fine = 0;
        foreach (string name in SkinNames)
        {
            string path = UiSkin.Default.PathOf(name);
            bool ok = path == UiSkin.Root + "/" + name + ".svg" && UiSkin.Default.Texture(name) != null;
            if (ok)
            {
                using Godot.FileAccess f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
                ok = f != null && !f.GetAsText().Contains("<text", StringComparison.Ordinal);
            }
            Expect(ok, $"skin: the default set draws '{name}' as an SVG without text ({path ?? "missing"})");
            if (ok) fine++;
        }
        // A realm with no folder at all still finds every picture.
        var vkSkin = new UiSkin("vk", "vk");
        bool all = true;
        foreach (string name in SkinNames) all &= vkSkin.PathOf(name) == UiSkin.Default.PathOf(name);
        Expect(all, "skin: a realm that draws nothing of its own falls back to the default for every picture");
        GD.Print($"  skin     realm → main realm → default; {fine} of {SkinNames.Length} default pictures found, none with SVG text");
    }

    /// <summary>The status cluster, the hearts and the boss bar on the real HUD, with one fighter.</summary>
    private async Task CheckStatusAndBossBar()
    {
        (string id, string scenePath) = Array.Find(ProtagonistRoster.Entries, e => e.Id == "Pomegraknight");
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        var hud = ResourceLoader.Load<PackedScene>("res://Scenes/Hud.tscn").Instantiate<Hud>();
        stage.AddChild(hud);
        var body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<CharacterController>();
        stage.AddChild(body);
        body.GlobalPosition = new Vector2(0f, FloorY - 80f);
        body.UseControls(new VirtualPad());
        hud.SetPlayer(body);
        hud.SetPortrait(id);
        hud.SetHp(200f, 200f);
        await Frames(2);
        SetDebug(false);

        // The HP ring: full, then a blow — the chip stands over what was lost, then drains.
        HpGauge ring = hud.HpRing;
        Expect(Near(ring.HpShare, 1f) && Near(ring.ChipShare, 1f) && !ring.Chipping, $"ring: full HP fills the ring ({ring.HpShare:0.00})");
        Expect(ring.TickCount == 7, $"ring: 200 HP is ticked every 25 ({ring.TickCount} ticks)");
        hud.SetHp(150f, 200f);
        Expect(Near(ring.HpShare, 0.75f) && Near(ring.ChipShare, 1f) && ring.Chipping,
            $"ring: a blow of 50 leaves three quarters, the chip still over the lost quarter ({ring.HpShare:0.00}, chip {ring.ChipShare:0.00})");
        float held = await Seconds(HpGauge.ChipHoldSec * 0.6f);
        Expect(ring.ChipShare > 0.97f, $"ring: the chip stands a moment ({ring.ChipShare:0.00} after {held:0.00} s)");
        float drained = await Until(() => !ring.Chipping, 4f);
        Expect(!ring.Chipping && Near(ring.ChipShare, ring.HpShare) && drained + held >= HpGauge.ChipHoldSec,
            $"ring: then it drains to the HP left ({ring.ChipShare:0.00} vs {ring.HpShare:0.00}, gone {held + drained:0.00} s after the blow)");
        hud.SetHp(180f, 200f);
        Expect(Near(ring.HpShare, 0.9f) && Near(ring.ChipShare, 0.9f) && !ring.Chipping, "ring: a heal fills at once, with no chip");
        hud.SetHp(100f, 200f, 50f, 50f);
        Expect(Near(ring.HpShare, 0.5f) && Near(ring.ShieldShare, 0.75f) && Near(ring.TempShare, 1f),
            $"ring: shield, then temporary HP, ride past the HP ({ring.HpShare:0.00} / {ring.ShieldShare:0.00} / {ring.TempShare:0.00})");
        hud.SetHp(200f, 200f, 100f, 0f);
        Expect(Near(ring.HpShare, 2f / 3f) && Near(ring.ShieldShare, 1f), $"ring: a shield past the maximum rescales the ring ({ring.HpShare:0.00})");
        Expect(ring.PicturePath("hp") == UiSkin.Default.PathOf("hp_ring_hp"), $"ring: drawn from the skin ({ring.PicturePath("hp")})");

        // Numbers: debug mode only.
        hud.SetHp(150f, 200f);
        await Frames(2);
        Expect(!hud.HpTextShown, "numbers: the player's HP shows no numbers outside debug mode");
        SetDebug(true);
        await Frames(2);
        Expect(hud.HpTextShown && hud.HpText == "150 / 200", $"numbers: debug mode shows the HP in numbers ('{hud.HpText}')");
        SetDebug(false);
        await Frames(2);
        Expect(!hud.HpTextShown, "numbers: and hides them again when it ends");

        // The item circle: always there.
        hud.SetHeldItem(null, 0f, 0f);
        string empty = UiSkin.Default.PathOf("item_empty");
        Expect(hud.ItemSlotShown && hud.ItemIconPath == empty, $"item: with nothing held the circle stays, with the pale picture ({hud.ItemIconPath})");
        Expect(hud.ItemKeyText == "F", $"item: the circle names its key ('{hud.ItemKeyText}')");
        ItemCatalog.TryGet(RopeId, out ItemDef rope);
        hud.SetHeldItem(RopeId, 0f, 0f);
        Expect(hud.ItemSlotShown && rope != null && hud.ItemIconPath == rope.IconPath, $"item: a held item shows its own icon ({hud.ItemIconPath})");
        hud.SetHeldItem(null, 0f, 0f);
        Expect(hud.ItemIconPath == empty, "item: dropping it brings the pale picture back");

        // Hearts.
        hud.SetLives(2, 3);
        Expect(hud.Lives.Visible && hud.Lives.Remaining == 2 && hud.Lives.Max == 3 && hud.Lives.HeartPath(true) == UiSkin.Default.PathOf("heart_full"),
            $"hearts: two of three left ({hud.Lives.Remaining}/{hud.Lives.Max})");
        hud.SetLives(1, 1);
        Expect(hud.Lives.Remaining == 1 && hud.Lives.Max == 1, "hearts: a run's one life is one heart");

        await CheckBossBar(hud);
        CheckLayout(hud);

        stage.QueueFree();
        await Frames(2);
    }

    private async Task CheckBossBar(Hud hud)
    {
        BossBar bar = hud.Boss;
        hud.SetBossBar(null);
        Expect(!bar.Shown && Near(hud.ToastTopNow, 110f), "boss bar: hidden with no boss, the toast in its old place");

        const float max = 600f;
        var state = new BossBarState(true, max, max, 0f, 0f, "Pomegraknight", null, "");
        hud.SetBossBar(state);
        await Frames(2);
        Expect(bar.Shown && bar.Band == HpBand.Full && bar.FacePath == Mugshots.FacePath("Pomegraknight", HpBand.Full),
            $"boss bar: shows her full-HP face ({bar.FacePath})");
        Expect(Near(bar.Gauge.HpShare, 1f) && bar.ItemPath == UiSkin.Default.PathOf("item_empty") && !bar.NumbersShown && bar.CaptionText == "",
            $"boss bar: full, an empty item circle, no numbers outside debug mode ({bar.Gauge.HpShare:0.00}, {bar.ItemPath})");
        Expect(hud.ToastTopNow >= bar.BarRect.End.Y, $"boss bar: the toast moves under it ({hud.ToastTopNow:0} vs {bar.BarRect.End.Y:0})");
        float inner = bar.Gauge.ShareOf(1f);
        Expect(inner > 0.1f && inner < 0.2f, $"boss bar: the fill starts past the face, so the last HP still shows (1 HP fills {inner:0.000})");

        // A blow of 200: the HP shrinks to the middle, the chip stands, the bar shakes, the face flinches, sparks fly.
        hud.SetBossBar(state with { Hp = 400f });
        Expect(Near(bar.Gauge.HpShare, bar.Gauge.ShareOf(400f)) && Near(bar.Gauge.ChipShare, 1f),
            $"boss bar: 400 of 600 left, the chip over the rest ({bar.Gauge.HpShare:0.00}, chip {bar.Gauge.ChipShare:0.00})");
        await Frames(1);
        Expect(bar.Shaking && bar.Flinching && bar.SparkCount > 0, $"boss bar: the blow shakes it, the face flinches, sparks fly ({bar.SparkCount})");
        Expect(bar.SparksBorn.Count == 2 && Mathf.Abs(bar.SparksBorn[0] - bar.SparksBorn[1]) > 1f
               && Mathf.Abs(Mathf.Abs(bar.SparksBorn[1] - bar.SparksBorn[0]) / 2f - bar.Gauge.HpShare * BossBar.FillWidth / 2f) < 1f,
            $"boss bar: the sparks fly from where the HP now ends ({string.Join(", ", bar.SparksBorn)} for {bar.Gauge.HpShare:0.00})");
        Expect(bar.Band == HpBand.Mid && bar.FacePath == Mugshots.FacePath("Pomegraknight", HpBand.Mid),
            $"boss bar: her face changes at the protagonists' thresholds (400/600 → {bar.Band})");
        if (_shots != null) await Screen("hud_boss_blow.png");
        await Until(() => !bar.Gauge.Chipping && !bar.Shaking && bar.SparkCount == 0, 4f);
        Expect(!bar.Shaking && !bar.Flinching && bar.SparkCount == 0 && Near(bar.Gauge.ChipShare, bar.Gauge.HpShare),
            "boss bar: the blow settles: still, the chip drained, the sparks gone");

        // Shell, lock, item, caption, numbers.
        hud.SetBossBar(state with { Hp = 300f, Shield = 100f, LockShare = 0.1f, HeldItemDefId = RopeId, Caption = "Hell" });
        ItemCatalog.TryGet(RopeId, out ItemDef rope);
        Expect(bar.Gauge.ShieldShare > bar.Gauge.HpShare && Near(bar.Gauge.LockShare, bar.Gauge.ShareOf(60f)),
            $"boss bar: a shell rides past the HP, the lock is gold over its share ({bar.Gauge.ShieldShare:0.00}, lock {bar.Gauge.LockShare:0.00})");
        Expect(rope != null && bar.ItemPath == rope.IconPath && bar.CaptionText == "Hell",
            $"boss bar: the item it holds sits over its face; the caption shows ({bar.ItemPath}, '{bar.CaptionText}')");
        SetDebug(true);
        hud.SetBossBar(state with { Hp = 300f, Shield = 100f });
        Expect(bar.NumbersShown && bar.NumbersText == "300 / 600  +100", $"boss bar: debug mode shows its numbers ('{bar.NumbersText}')");
        if (_shots != null) { await Frames(2); await Screen("hud_boss_debug.png"); }
        SetDebug(false);
        hud.SetBossBar(state with { Hp = 300f });
        Expect(!bar.NumbersShown, "boss bar: and hides them when it ends");

        // The generic faces for a boss without a hero's.
        hud.SetBossBar(state with { FaceId = null, Hp = 150f });
        await Frames(1);
        Expect(bar.Band == HpBand.Low && bar.FacePath == MugshotTable.GenericPath(HpBand.Low),
            $"boss bar: a boss without a hero's faces wears the generic ones ({bar.FacePath})");

        // A defeat: the down face, an empty bar, a moment, then it fades.
        hud.SetBossBar(state with { FaceId = null, Alive = false, Hp = 0f });
        Expect(bar.Band == HpBand.Dead && Near(bar.Gauge.HpShare, 0f) && bar.FacePath == MugshotTable.GenericPath(HpBand.Dead),
            $"boss bar: a fallen boss shows the down face over an empty bar ({bar.Band}, {bar.Gauge.HpShare:0.00})");
        await Seconds(BossBar.HoldDownSec * 0.5f);
        Expect(bar.Shown && bar.Alpha > 0.99f, $"boss bar: it holds a moment ({bar.Alpha:0.00})");
        float gone = await Until(() => !bar.Shown, BossBar.HoldDownSec + BossBar.FadeSec + 2f);
        Expect(!bar.Shown, $"boss bar: then it fades away (after {gone:0.00} s more)");

        // A new fight brings it back, its first values no blow.
        hud.SetBossBar(state with { Hp = 500f });
        await Frames(1);
        Expect(bar.Shown && !bar.Shaking && Near(bar.Gauge.ChipShare, bar.Gauge.HpShare) && bar.Alpha > 0.99f,
            "boss bar: a new boss's first values are no blow");
        GD.Print($"  hudboss  ring, chip, numbers in debug only, item circle, hearts; the boss bar's faces, blow, shell, lock and fade");
    }

    /// <summary>Nothing covers anything at the narrowest screen (the default window).</summary>
    private void CheckLayout(Hud hud)
    {
        BossBar bar = hud.Boss;
        Rect2 face = bar.FaceRect, item = bar.ItemRect, track = bar.BarRect;
        foreach (string name in new[] { "MissionTitleLabel", "ProgressLabel", "TimerLabel", "RulesLabel" })
        {
            Rect2 label = hud.GetNode<Control>(name).GetGlobalRect();
            Expect(!label.Intersects(face) && !label.Intersects(item) && !label.Intersects(track),
                $"layout: the boss bar clears {name} ({label} vs face {face}, item {item}, bar {track})");
        }
        Rect2 hearts = hud.Lives.GetGlobalRect();
        foreach (string name in new[] { "VersionLabel", "RulesLabel" })
            Expect(!hud.GetNode<Control>(name).GetGlobalRect().Intersects(hearts), $"layout: the hearts clear {name} ({hearts})");

        Rect2 ringRect = hud.HpRing.GetGlobalRect();
        Vector2 centre = ringRect.GetCenter();
        float r = ringRect.Size.X / 2f;
        var slots = new List<(string Name, Vector2 Centre, float R)>();
        foreach (string name in new[] { "ShiftSlot", "ESlot", "ItemSlot", "SwitchSlot" })
        {
            Rect2 slot = hud.GetNode<Control>("StatusCluster/" + name).GetGlobalRect();
            slots.Add((name, slot.GetCenter(), slot.Size.X / 2f));
            float gap = slot.GetCenter().DistanceTo(centre) - r - slot.Size.X / 2f;
            Expect(gap >= 1f, $"layout: {name} clears the HP ring (gap {gap:0.0} px)");
            Expect(slot.End.Y <= hud.GetViewport().GetVisibleRect().Size.Y && slot.Position.X >= 0f, $"layout: {name} is on screen");
        }
        for (int i = 0; i < slots.Count; i++)
            for (int j = i + 1; j < slots.Count; j++)
            {
                float gap = slots[i].Centre.DistanceTo(slots[j].Centre) - slots[i].R - slots[j].R;
                Expect(gap >= 1f, $"layout: {slots[i].Name} and {slots[j].Name} do not touch (gap {gap:0.0} px)");
            }
        Rect2 fKey = hud.GetNode<Control>("StatusCluster/ItemSlot/KeyLabel").GetGlobalRect();
        Expect(!fKey.Intersects(hud.GetNode<Control>("StatusCluster/SwitchSlot").GetGlobalRect()), "layout: F's key clears the Switch slot");
        Expect(ringRect.Position.X >= 0f && ringRect.End.Y <= hud.GetViewport().GetVisibleRect().Size.Y, $"layout: the HP ring is on screen ({ringRect})");
    }

    /// <summary>Debug mode on or off, the way its button turns it.</summary>
    private static void SetDebug(bool on)
    {
        DebugManager debug = DebugManager.Instance;
        if (debug == null || debug.Enabled == on) return;
        typeof(DebugManager).GetMethod("OnToggle", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(debug, null);
    }

    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.01f;

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Waits this long of the HUD's own time (process frames); returns the time waited.</summary>
    private async Task<float> Seconds(float seconds)
    {
        float waited = 0f;
        while (waited < seconds)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            waited += (float)GetProcessDeltaTime();
        }
        return waited;
    }

    /// <summary>Waits until <paramref name="done"/>, at most <paramref name="budget"/> seconds; returns the time waited.</summary>
    private async Task<float> Until(Func<bool> done, float budget)
    {
        float waited = 0f;
        while (!done() && waited < budget)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            waited += (float)GetProcessDeltaTime();
        }
        return waited;
    }

    /// <summary>The whole screen now, saved as <paramref name="file"/>.</summary>
    private async Task Screen(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_shots, file));
    }

    /// <summary>The status cluster on screen now (the bottom-left corner), saved as <paramref name="file"/>.</summary>
    private async Task<Image> Cluster(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image screen = GetViewport().GetTexture().GetImage();
        Vector2I size = screen.GetSize();
        Image cluster = screen.GetRegion(new Rect2I(0, size.Y - 240, 300, 240));
        cluster.SavePng(Path.Combine(_shots, file));
        return cluster;
    }

    private void SaveStrip()
    {
        Strip(_resting, "skill_slots_rest.png");
        Strip(_clusters, "skill_slots.png");
    }

    private void Strip(List<(string Id, Image Cluster)> clusters, string file)
    {
        if (clusters.Count == 0) return;
        int w = clusters[0].Cluster.GetWidth(), h = clusters[0].Cluster.GetHeight();
        Image strip = Image.CreateEmpty(w * clusters.Count, h, false, Image.Format.Rgba8);
        for (int i = 0; i < clusters.Count; i++)
        {
            Image c = clusters[i].Cluster;
            c.Convert(Image.Format.Rgba8);
            strip.BlitRect(c, new Rect2I(0, 0, w, h), new Vector2I(i * w, 0));
        }
        strip.SavePng(Path.Combine(_shots, file));
    }
}
