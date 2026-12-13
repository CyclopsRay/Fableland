using System;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Items;
using Fableland.Map;
using Fableland.Run;
using Fableland.UI;
using Godot;

namespace Fableland.Menu;

/// <summary>What one page of the book holds: a save slot read from disk (empty, written, or
/// smudged — unreadable), or the Endless darkness page.</summary>
public sealed class BookPage
{
    public enum Kinds { Empty, Written, Smudged, Endless }

    /// <summary>0…2, or -1 for the Endless darkness page.</summary>
    public int Slot { get; private init; }
    public Kinds Kind { get; private init; }
    /// <summary>The save, migrated as the loader would (written pages only).</summary>
    public RunSaveData Save { get; private init; }
    /// <summary>Why the save cannot be read (smudged pages only).</summary>
    public string Error { get; private init; }

    /// <summary>The run's seed (written pages), else "".</summary>
    public string Seed => Kind == Kinds.Written ? Save?.Seed ?? "" : "";

    /// <summary>Read a slot. An unreadable save is not an empty one (KNOWLEDGE v0.9.0): it is a
    /// smudged page, which the quill can still write a new game over.</summary>
    public static BookPage Read(int slot)
    {
        SaveSlotInfo info = SaveGameService.GetSlotInfo(slot);
        if (!info.Occupied) return new BookPage { Slot = slot, Kind = Kinds.Empty };
        if (!string.IsNullOrEmpty(info.Error) || !SaveGameService.TryRead(slot, out RunSaveData save, out string error))
            return new BookPage { Slot = slot, Kind = Kinds.Smudged, Error = info.Error ?? "The save cannot be read." };
        _ = error;
        return new BookPage { Slot = slot, Kind = Kinds.Written, Save = save };
    }

    /// <summary>Endless darkness's own page (its single save is not built yet: a blank page).</summary>
    public static BookPage Endless() => new() { Slot = -1, Kind = Kinds.Endless };
}

/// <summary>
/// Writes a page of the book — what a save holds, as the owner asked for it (Docs/MainPage.gdd
/// §5b): on the left the slot, the fighters (HP-band faces, the battle team first, the one in
/// play ringed in gold, the circle under each its held item), the day, the wonder cores and
/// stamina, the world the run began in; on the right the run's five worlds (the ones set foot in
/// inked, the rest faint) and zone 6's variant once reached, the backpack, the tally, and "A
/// battle waits" for a save made mid-fight. An empty page stays blank but for its folio.
/// Everything is laid out flat, in a page's own pixels (<see cref="Size"/>); a
/// <see cref="CurledPage"/> bends it onto the paper.
/// </summary>
public static class PageWriting
{
    /// <summary>A page's flat writing area, in its own pixels (drawn at about 0.63 of this on the
    /// book).</summary>
    public static readonly Vector2 Size = new(560f, 660f);

    // The fighters' row: a fixed window; past three, each face shrinks so five still fit.
    public const float RowWidth = 460f;
    public const float RowGap = 16f;
    public const float FullFace = 132f;
    public const int MostFighters = 5;
    public const int BackpackRow = 8;

    /// <summary>The face size for a row of this many fighters.</summary>
    public static float FaceSize(int fighters) =>
        fighters <= 3 ? FullFace : (RowWidth - (fighters - 1) * RowGap) / fighters;

    public static void Write(BookPage page, Control left, Control right)
    {
        Clear(left);
        Clear(right);
        string folio = page.Kind == BookPage.Kinds.Endless ? "— ∞ —" : $"— {page.Slot + 1} —";
        Place(left, BookInk.Write(folio, BookInk.Italic, 24, BookInk.FaintInk, HorizontalAlignment.Center), new Vector2(0, 612), new Vector2(Size.X, 34)).Name = "Folio";
        switch (page.Kind)
        {
            case BookPage.Kinds.Written:
                WriteLeft(page, left);
                WriteRight(page.Save, right);
                break;
            case BookPage.Kinds.Smudged:
                WriteSmudge(page, left);
                break;
        }
    }

    private static void Clear(Control page)
    {
        foreach (Node child in page.GetChildren())
        {
            page.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static T Place<T>(Control page, T node, Vector2 at, Vector2 size = default) where T : Control
    {
        node.Position = at;
        if (size != default) node.Size = size;
        page.AddChild(node);
        return node;
    }

    // ---------------------------------------------------------------- left page

    private static void WriteLeft(BookPage page, Control left)
    {
        RunSaveData save = page.Save;
        Place(left, BookInk.Write($"Save {page.Slot + 1}", BookInk.Italic, 58, BookInk.Ink), new Vector2(30, 10)).Name = "Heading";
        Place(left, new ColorRect { Color = new Color(BookInk.Ink, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(32, 90), new Vector2(420, 3));

        List<ProtagonistSaveData> fighters = FightersInOrder(save, out string inPlay);
        var row = Place(left, new Control { Name = "Fighters", MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(40, 112), new Vector2(RowWidth, 210));
        float face = FaceSize(fighters.Count);
        for (int i = 0; i < fighters.Count; i++)
        {
            ProtagonistSaveData fighter = fighters[i];
            bool inTeam = save.ActiveBuild?.Contains(fighter.Id) == true;
            float x = i * (face + RowGap);
            var portrait = InkCircle(FaceOf(fighter, out Color tint), face, ring: fighter.Id == inPlay ? new Color(0.62f, 0.44f, 0.10f, 1f) : BookInk.Ink,
                ringWidth: fighter.Id == inPlay ? 0.11f : 0.07f, fade: inTeam ? 1f : 0.55f);
            portrait.SelfModulate = tint;
            portrait.Name = "Face_" + fighter.Id;
            portrait.TooltipText = fighter.Id;
            Place(row, portrait, new Vector2(x, 0), new Vector2(face, face));

            float item = face * 0.44f;
            Texture2D icon = null;
            if (!string.IsNullOrWhiteSpace(fighter.HeldItemDefId) && ItemCatalog.TryGet(fighter.HeldItemDefId, out ItemDef def)
                && !string.IsNullOrWhiteSpace(def.IconPath) && ResourceLoader.Exists(def.IconPath))
                icon = GD.Load<Texture2D>(def.IconPath);
            var circle = InkCircle(icon, item, ring: BookInk.Ink, ringWidth: 0.12f, fade: inTeam ? 1f : 0.55f);
            circle.Name = "Held_" + fighter.Id + (icon == null ? "_none" : "_" + fighter.HeldItemDefId);
            Place(row, circle, new Vector2(x + (face - item) / 2f, face + 8f), new Vector2(item, item));
        }

        // The day sits under the row as tall as it is: faces and their item circles.
        float y = 112 + face + face * 0.44f + 40f;
        string day = save.InVoid ? "Day ???" : $"Day {Math.Max(1, save.Day)}";
        Place(left, BookInk.Write(day, BookInk.Italic, 50, BookInk.Ink), new Vector2(36, y)).Name = "Day";
        Place(left, BookInk.Write($"Wonder cores   {Math.Max(0, save.WonderCores)}", BookInk.Hand, 30, BookInk.Ink), new Vector2(40, y + 70)).Name = "Cores";
        Place(left, BookInk.Write($"Stamina   {Math.Clamp(save.Stamina, 0, RunState.MaxStamina)} / {RunState.MaxStamina}", BookInk.Hand, 30, BookInk.Ink), new Vector2(40, y + 110)).Name = "Stamina";

        string home = HomeOf(save);
        var began = Place(left, new HBoxContainer { Name = "Began", MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(40, y + 160));
        began.AddThemeConstantOverride("separation", 8);
        began.AddChild(BookInk.Write("Began in", BookInk.Hand, 28, BookInk.Ink));
        began.AddChild(BookInk.Write(BookInk.WorldName(home), BookInk.Italic, 28, BookInk.WorldInk(home)));
    }

    /// <summary>The battle team in its order, then the bench; at most five. <paramref name="inPlay"/>
    /// is the one the next battle starts with.</summary>
    public static List<ProtagonistSaveData> FightersInOrder(RunSaveData save, out string inPlay)
    {
        var owned = new List<ProtagonistSaveData>();
        foreach (ProtagonistSaveData p in save.Owned ?? new List<ProtagonistSaveData>())
            if (p != null && !string.IsNullOrWhiteSpace(p.Id) && !owned.Exists(o => o.Id == p.Id)) owned.Add(p);
        var ordered = new List<ProtagonistSaveData>();
        foreach (string id in save.ActiveBuild ?? new List<string>())
        {
            ProtagonistSaveData p = owned.Find(o => o.Id == id);
            if (p != null && !ordered.Contains(p)) ordered.Add(p);
        }
        foreach (ProtagonistSaveData p in owned)
            if (!ordered.Contains(p)) ordered.Add(p);
        if (ordered.Count > MostFighters) ordered.RemoveRange(MostFighters, ordered.Count - MostFighters);
        var team = save.ActiveBuild ?? new List<string>();
        inPlay = team.Count > 0 ? team[Math.Clamp(save.ActiveProtagonistIndex, 0, team.Count - 1)] : ordered.Count > 0 ? ordered[0].Id : "";
        return ordered;
    }

    /// <summary>The fighter's face for its HP band, as the HUD picks it: its own face for the band,
    /// else its one old face (flushed as HP falls), else the generic mood face.</summary>
    public static Texture2D FaceOf(ProtagonistSaveData fighter, out Color tint)
    {
        HpBand band = MugshotTable.BandOf(Math.Clamp(fighter.HpRatio, 0f, 1f), 1f);
        string own = Mugshots.FacePath(fighter.Id, band);
        string single = own == null ? Mugshots.SingleFacePath(fighter.Id) : null;
        tint = single == null ? Colors.White : band switch
        {
            HpBand.Dead => new Color(0.35f, 0.35f, 0.38f),
            HpBand.Critical => new Color(1f, 0.45f, 0.45f),
            HpBand.Low => new Color(1f, 0.72f, 0.72f),
            _ => Colors.White,
        };
        return Mugshots.Load(own ?? single ?? MugshotTable.GenericPath(band));
    }

    public static string HomeOf(RunSaveData save) =>
        string.IsNullOrWhiteSpace(save?.HomeWorld) ? MapGenerator.PomegraknightHome : save.HomeWorld.Trim().ToUpperInvariant();

    private static TextureRect InkCircle(Texture2D picture, float size, Color ring, float ringWidth, float fade)
    {
        var material = new ShaderMaterial { Shader = BookInk.InkCircle };
        material.SetShaderParameter("ring_colour", ring);
        material.SetShaderParameter("backdrop", BookInk.Paper);
        material.SetShaderParameter("ring_width", ringWidth);
        material.SetShaderParameter("fade", fade);
        material.SetShaderParameter("picture_alpha", picture == null ? 0f : 1f);
        var rect = new TextureRect
        {
            Texture = picture ?? BookInk.Blank,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Material = material,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(size, size),
        };
        Mugshots.Smooth(rect);
        return rect;
    }

    // ---------------------------------------------------------------- right page

    private static void WriteRight(RunSaveData save, Control right)
    {
        Place(right, BookInk.Write("Worlds", BookInk.Italic, 36, BookInk.Ink), new Vector2(40, 12)).Name = "WorldsHeading";
        string home = HomeOf(save);
        var visited = new HashSet<string>(save.WorldsVisited ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        List<WorldDef> worlds = MapGenerator.PickWorlds(save.Seed, home, WorldDef.Resolve(save.WorldPool));
        float y = 62f;
        foreach (WorldDef world in worlds)
        {
            bool been = visited.Contains(world.Abbr);
            var line = Place(right, new HBoxContainer { Name = "World_" + world.Abbr + (been ? "_inked" : "_faint"), MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(48, y));
            line.AddThemeConstantOverride("separation", 12);
            Color dot = BookInk.WorldInk(world.Abbr);
            line.AddChild(BookInk.Write("●", BookInk.Hand, 26, been ? dot : new Color(dot, 0.30f)));
            line.AddChild(BookInk.Write(BookInk.WorldNameCapital(world.Abbr), BookInk.Hand, 28, been ? BookInk.Ink : BookInk.FaintInk));
            y += 42f;
        }

        Zone6VariantDef variant = Zone6Table.Variant(save.Zone6?.VariantId);
        if (variant != null && ReachedZoneSix(save))
            Place(right, BookInk.Write($"Zone 6 — {variant.Name}", BookInk.Italic, 28, new Color(0.24f, 0.10f, 0.26f, 0.95f)), new Vector2(48, y + 4)).Name = "Zone6";

        Place(right, BookInk.Write("Backpack", BookInk.Italic, 32, BookInk.Ink), new Vector2(40, 336)).Name = "BackpackHeading";
        var items = save.Items ?? new List<ItemSaveData>();
        var icons = Place(right, new Control { Name = "Backpack", MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(48, 384), new Vector2(480, 56));
        int shown = 0;
        foreach (ItemSaveData item in items)
        {
            if (item == null || !ItemCatalog.TryGet(item.DefId, out ItemDef def)) continue;
            if (shown == BackpackRow) break;
            Texture2D icon = !string.IsNullOrWhiteSpace(def.IconPath) && ResourceLoader.Exists(def.IconPath) ? GD.Load<Texture2D>(def.IconPath) : null;
            var circle = InkCircle(icon, 50f, BookInk.Ink, 0.10f, 1f);
            circle.Name = "Item_" + def.Id;
            circle.TooltipText = def.DisplayName;
            Place(icons, circle, new Vector2(shown * 58f, 0), new Vector2(50, 50));
            shown++;
        }
        int known = 0;
        foreach (ItemSaveData item in items) if (item != null && ItemCatalog.Contains(item.DefId)) known++;
        if (known > shown)
            Place(icons, BookInk.Write($"+{known - shown}", BookInk.Hand, 28, BookInk.Ink), new Vector2(shown * 58f + 4, 8)).Name = "More";
        if (known == 0)
            Place(icons, BookInk.Write("empty", BookInk.Italic, 26, BookInk.FaintInk), new Vector2(4, 6)).Name = "Empty";

        Place(right, BookInk.Write($"{save.NodesTraversed} places crossed  ·  {save.GoalsSucceeded} goals met", BookInk.Hand, 24, BookInk.Ink), new Vector2(44, 466)).Name = "TallyA";
        Place(right, BookInk.Write($"{save.ProtagonistsCollected} fighters found  ·  {save.ItemsCollected} items found", BookInk.Hand, 24, BookInk.Ink), new Vector2(44, 502)).Name = "TallyB";

        // What the story is about: the run's difficulty (NODES.gdd §11). A save from before stories tells
        // the gentlest, which is the game as it was. (Until v0.21 this line was "A battle waits.", for a
        // save made inside a fight; a save holds no fight now, and every one opens on the map.)
        StoryDef story = StoryTable.OrDefault(save.Story);
        Place(right, BookInk.Write($"A story about {story.Word}.", BookInk.Italic, 34, WorldPicker.StoryInk(story.Id)), new Vector2(44, 552)).Name = "Story";
        if (save.Map?.Ship != null && string.IsNullOrWhiteSpace(save.Map.Ship.LandingNodeId))
            Place(right, BookInk.Write("The ship is still at sea.", BookInk.Hand, 24, BookInk.Ink), new Vector2(46, 600)).Name = "AtSea";
    }

    /// <summary>Zone 6's variant is known once the run has set foot there.</summary>
    public static bool ReachedZoneSix(RunSaveData save)
    {
        if (save.InVoid) return true;
        foreach (string id in save.VisitedNodeIds ?? new List<string>())
            if (id != null && id.StartsWith("XX-", StringComparison.Ordinal)) return true;
        return false;
    }

    // ---------------------------------------------------------------- a smudged page

    private static void WriteSmudge(BookPage page, Control left)
    {
        var blots = Place(left, new Control { Name = "Smudge", MouseFilter = Control.MouseFilterEnum.Ignore }, new Vector2(0, 0), Size);
        (float x, float y, float r, float a)[] spots = { (210, 250, 170, 0.50f), (320, 300, 130, 0.42f), (150, 340, 110, 0.36f), (290, 190, 90, 0.30f) };
        foreach ((float x, float y, float r, float a) in spots)
            Place(blots, new TextureRect
            {
                Texture = BookInk.Spot(new Color(0.17f, 0.12f, 0.10f, a)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            }, new Vector2(x - r, y - r), new Vector2(r * 2, r * 2));
        Place(left, BookInk.Write($"Save {page.Slot + 1}", BookInk.Italic, 58, BookInk.Ink), new Vector2(30, 10)).Name = "Heading";
        Place(left, BookInk.Write("This page is smudged.", BookInk.Italic, 36, BookInk.Ink), new Vector2(36, 430)).Name = "Smudged";
        var why = BookInk.Write(page.Error ?? "", BookInk.Hand, 22, BookInk.Ink);
        why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        why.Name = "Why";
        Place(left, why, new Vector2(38, 482), new Vector2(480, 120));
    }
}
