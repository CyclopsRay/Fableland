namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.IO;

/// <summary>MapObjects.gdd §2 — format 4 on disk: objects, events and bounds survive a save and
/// a load; a map without them is still format 3, with none of their keys.</summary>
public static partial class MapJson
{
    public static List<string> ObjectsRoundTripSelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("objects round-trip: " + what); }

        // A map with nothing of format 4 is written as format 3 — no new key appears.
        var plain = MapDocument.CreateNew("Plain");
        MapDocumentQueries.Battlefield(plain).Tiles.Add(new PlacedTile { DefId = "ground.stone", X = 1, Y = 5 });
        MapDocumentQueries.Battlefield(plain).Objects = new List<PlacedObject>();   // emptied by an editor
        plain.Events = new List<MapEventData>();
        string plainText = WriteToTemp(plain, out MapDocument plainBack, failures);
        Check(plainText != null && !plainText.Contains("\"Objects\"") && !plainText.Contains("\"Events\"") &&
              !plainText.Contains("\"Bounds\"") && plainText.Contains("\"Version\": 3"),
            "a map without objects, events or bounds must be written as format 3 with none of their keys");
        Check(plainBack != null && plainBack.Version == MapDocument.CurrentVersion, "a format-3 map must load as format 3");

        // Every format-4 field survives.
        var doc = MapDocument.CreateNew("Objects");
        doc.Bounds = MapBounds.Sealed;
        doc.Events = new List<MapEventData>
        {
            new()
            {
                Type = "tsunami", From = "east", SafeAboveM = 9f, CooldownSec = 20f,
                Trigger = new MapEventTrigger { CalmSeconds = 25f, LingerZone = new[] { 62f, 72f }, LingerSeconds = 5f },
            },
        };
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.Objects = new List<PlacedObject>
        {
            new() { Id = "o1", Kind = "vk.castle_gatehouse", X = 768.5f, Y = 1536f, Rot = -12.5f, FlipX = true },
            new() { Id = "o2", Kind = "core.goal", X = 0f, Y = 0f, Parent = "o1", Socket = "goal",
                Props = new Dictionary<string, string> { ["for"] = "claim,protect" } },
            new() { Id = "o3", Kind = "core.grey_oneway", X = 1024f, Y = 960f,
                Geometry = new ColliderDef { Shape = ColliderShapes.Polyline, Points = new[] { new[] { -128f, 0f }, new[] { 128f, -48f } }, Tags = new List<string> { "ledge" } },
                Motion = new MotionDef { Type = ObjectMotion.Bob, Amplitude = new[] { 0f, 12f }, PeriodSec = 4f } },
            // §7: a copy's clock and its parts' own motions (a null one stops the part).
            new() { Id = "o4", Kind = "vk.crane", X = 2048f, Y = 1536f, PhaseSec = 2.5f,
                PartMotions = new Dictionary<string, MotionDef>
                {
                    ["net"] = new MotionDef { Type = ObjectMotion.Path, Points = new[] { new[] { 0f, 0f }, new[] { 0f, 300f } }, PeriodSec = 18f, Mode = "pingpong" },
                    ["trolley"] = null,
                } },
            new() { Id = "o5", Kind = "vk.crane", X = 3072f, Y = 1536f, PartMotions = new Dictionary<string, MotionDef>() },
        };
        string text = WriteToTemp(doc, out MapDocument back, failures);
        Check(text != null && text.Contains("\"Version\": 4"), "a map with objects must be written as format 4");
        Check(text != null && !text.Contains("\"Rot\": 0") && !text.Contains("\"FlipX\": false") &&
              !text.Contains("\"PhaseSec\": 0") && !text.Contains("\"PartMotions\": {}"),
            "an object's defaults must not be written (an emptied PartMotions included)");
        if (back == null) { failures.Add("objects round-trip: the format-4 map did not load"); return failures; }
        foreach (string difference in Differences(doc, back)) failures.Add("objects round-trip: " + difference);
        MapLayerData backField = MapDocumentQueries.Battlefield(back);
        Check(backField.Objects is { Count: 5 }, "five objects must come back");
        if (backField.Objects is { Count: 5 })
        {
            PlacedObject a = backField.Objects[0], b = backField.Objects[1], c = backField.Objects[2];
            Check(a.Kind == "vk.castle_gatehouse" && a.X == 768.5f && a.Y == 1536f && a.Rot == -12.5f && a.FlipX,
                "position, turn and flip");
            Check(b.Parent == "o1" && b.Socket == "goal" && b.Prop("for") == "claim,protect", "parent, socket and props");
            Check(c.Geometry?.Shape == ColliderShapes.Polyline && c.Geometry.Points?.Length == 2 &&
                  c.Geometry.Points[1][1] == -48f && c.Geometry.Tags?[0] == "ledge", "a greybox geometry");
            Check(c.Motion?.Type == ObjectMotion.Bob && c.Motion.Amplitude?[1] == 12f && c.Motion.PeriodSec == 4f, "a motion");
            PlacedObject d = backField.Objects[3], e = backField.Objects[4];
            Check(d.PhaseSec == 2.5f && d.PartMotions is { Count: 2 } && d.PartMotions["net"]?.PeriodSec == 18f &&
                  d.PartMotions["net"].Points?[1][1] == 300f && d.PartMotions.ContainsKey("trolley") && d.PartMotions["trolley"] == null,
                "a copy's PhaseSec and part motions (a null one kept as a stop)");
            Check(e.PhaseSec == 0f && e.PartMotions == null, "an emptied PartMotions comes back as none");
        }
        Check(back.Bounds == MapBounds.Sealed, "bounds");
        Check(back.Events is { Count: 1 } && back.Events[0].Trigger?.CalmSeconds == 25f &&
              back.Events[0].Trigger.LingerZone?[1] == 72f && back.Events[0].SafeAboveM == 9f, "an event and its trigger");

        // Loading repairs: a duplicate id, a missing parent, a pivot outside the layer.
        var wild = MapDocument.CreateNew("Wild");
        MapLayerData wf = MapDocumentQueries.Battlefield(wild);
        wf.GridW = 10;
        wf.GridH = 10;
        wf.Objects = new List<PlacedObject>
        {
            new() { Id = "x", Kind = "core.grey_solid", X = 64f, Y = 64f },
            new() { Id = "x", Kind = "core.grey_solid", X = 128f, Y = 64f },
            new() { Id = "y", Kind = "core.goal", X = 0f, Y = 0f, Parent = "nobody" },
            new() { Id = "z", Kind = "core.grey_solid", X = 5000f, Y = -3f, Rot = 540f },
        };
        WriteToTemp(wild, out MapDocument repaired, failures, expectWarnings: 3);
        MapLayerData rf = repaired == null ? null : MapDocumentQueries.Battlefield(repaired);
        Check(rf?.Objects is { Count: 4 }, "loading must keep every object it repairs");
        if (rf?.Objects is { Count: 4 })
        {
            Check(rf.Objects[0].Id == "x" && rf.Objects[1].Id != "x" && !string.IsNullOrEmpty(rf.Objects[1].Id), "a duplicate id gets a new one");
            Check(rf.Objects[2].Parent == null, "an attachment to a missing object is undone");
            Check(rf.Objects[3].X == 640f && rf.Objects[3].Y == 0f && rf.Objects[3].Rot == 180f, "a pivot outside is pulled in; a turn is normalised");
        }
        return failures;
    }

    private static string WriteToTemp(MapDocument doc, out MapDocument loaded, List<string> failures, int expectWarnings = 0)
    {
        loaded = null;
        string path = Path.Combine(Path.GetTempPath(), "fableland_objtest_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Save(doc, path);
            string text = File.ReadAllText(path);
            loaded = Load(path, out List<string> warnings);
            int unknownKind = warnings.FindAll(w => w.Contains("unknown kind")).Count;
            if (warnings.Count - unknownKind != expectWarnings)
                failures.Add($"objects round-trip: '{doc.Name}' loaded with {warnings.Count - unknownKind} warning(s), expected {expectWarnings}: {string.Join(" | ", warnings)}");
            return text;
        }
        catch (Exception e)
        {
            failures.Add("objects round-trip threw: " + e.Message);
            return null;
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { /* best effort */ }
        }
    }
}
