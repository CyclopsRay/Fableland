namespace Fableland.MapCreation.Playtest;

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.UI;

/// <summary>
/// An isolated, disposable runtime for Map Creation's Play button (MapCreation.gdd §7.1a).
/// It consumes the in-memory document without mutating it: visuals are parallaxed, while
/// gameplay nodes are constructed once in absolute world space. This keeps Farview magic
/// SoftVolumes deterministic even though their artwork moves with the camera.
///
/// Artwork, collision shapes and hazards come from the builders shared with the combat
/// arena (`Scripts/MapCreation/Runtime/`), so what plays here is what plays in a run.
///
/// A playtest is a tool, not a fight (§7.1a, the owner, 2026-12-13): the player cannot die —
/// hits and hazards land and count, but an HP floor (<see cref="NoDeathFloorSource"/>) keeps 1 HP,
/// and a fall out of the map puts the fighter back at the spawn — and a statistics window
/// (<see cref="DamageStatsWindow"/>) shows the damage dealt and taken, and what a training puppet
/// (<see cref="TrainingPuppet"/>) placed from it takes.
/// </summary>
public partial class MapPlaytestController : Node2D
{
    private const string LogTag = "MapPlaytest";
    private const string PomegraknightScenePath = "res://Scenes/Pomegraknight.tscn";

    /// <summary>The name of the HP floor that keeps the player alive here (<c>CharacterController.SetHpFloor</c>).</summary>
    public const string NoDeathFloorSource = "playtest";
    /// <summary>A fighter whose middle is this far under the map's bottom edge has fallen out of it.</summary>
    public static readonly float FallOutDepthPx = Units.Px(2f);

    private MapDocument _document;
    private Node2D _worldVisual;
    private Node2D _physics;
    private Node2D _hazards;
    private Node2D _entities;
    private ArenaEnvironmentController _environment;
    private CharacterController _player;
    private readonly List<MapParallaxLayer> _visualLayers = new();
    private MapObjectMotion _motion;
    private float _battlefieldWidth;
    private float _battlefieldHeight;
    private bool _escWasDown;
    private DamageStatsWindow _stats;
    private TrainingPuppet _puppet;

    /// <summary>Raised on Escape. The editor owns disposal and restoring its chrome.</summary>
    public event Action ExitRequested;

    /// <summary>The fighter being played (for checks).</summary>
    public CharacterController Player => _player;
    /// <summary>The statistics window (for checks).</summary>
    public DamageStatsWindow Stats => _stats;
    /// <summary>The training puppet, or null when none is placed.</summary>
    public TrainingPuppet Puppet => _puppet != null && IsInstanceValid(_puppet) && !_puppet.IsQueuedForDeletion() ? _puppet : null;
    /// <summary>Times a fall out of the map put the fighter back at the spawn (for checks).</summary>
    public int FallsCaught { get; private set; }

    /// <summary>Must be called before the controller is added to the scene tree.</summary>
    public void Initialize(MapDocument document)
    {
        if (IsInsideTree())
        {
            GD.PushError("MapPlaytestController: Initialize must run before AddChild.");
            return;
        }
        _document = document;
    }

    public override void _Ready()
    {
        if (_document?.Layers == null)
        {
            GD.PushError("MapPlaytestController: cannot playtest a map without layers.");
            ExitRequested?.Invoke();
            return;
        }

        Name = "MapPlaytest";
        BuildCanvas();

        _worldVisual = new Node2D { Name = "WorldVisual" };
        _physics = new Node2D { Name = "Physics" };
        _hazards = new Node2D { Name = "Hazards" };
        _entities = new Node2D { Name = "Entities" };
        AddChild(_worldVisual);
        AddChild(_physics);
        AddChild(_hazards);
        AddChild(_entities);

        // The controller enters before authored trigger tiles. They register themselves
        // immediately after instantiation, sharing the normal Arena event lifecycle.
        _environment = new ArenaEnvironmentController
        {
            Name = "Environment",
            CanvasPath = "../Canvas/Background",
            WorldVisualPath = "../WorldVisual",
            HazardsPath = "../Hazards",
            TsunamiTriggerPath = "",
        };
        AddChild(_environment);

        BuildVisualMap();
        BuildPhysicsMap();
        SpawnPomegraknight();
        BuildPlaytestHint();
        _escWasDown = Input.IsPhysicalKeyPressed(Key.Escape);
    }

    public override void _Process(double delta)
    {
        // This is presentation/session input rather than simulation input. It deliberately
        // stays out of _PhysicsProcess (T10 input rule) and detects the edge so a held Escape
        // that launched Play does not immediately close it.
        bool escapeDown = Input.IsPhysicalKeyPressed(Key.Escape);
        if (escapeDown && !_escWasDown)
        {
            _escWasDown = true;
            ExitRequested?.Invoke();
            return;
        }
        _escWasDown = escapeDown;
    }

    public override void _PhysicsProcess(double delta)
    {
        // A fall out of the map is not a death here: the fighter is put back at the spawn, as a
        // respawn does (full HP, the respawn's short grace), and no life is lost.
        if (_player == null || !IsInstanceValid(_player) || _battlefieldHeight <= 0f) return;
        if (_player.GlobalPosition.Y > _battlefieldHeight + FallOutDepthPx) ReturnToSpawn("fell out of the map");
    }

    private void ReturnToSpawn(string why)
    {
        _player.Respawn();
        _player.SetHpFloor(NoDeathFloorSource, 1f);
        FallsCaught++;
        GD.Print($"[MapPlaytest] the fighter {why}: back at the spawn.");
    }

    /// <summary>Nothing in the playtest should get past the HP floor; if something ever does, the fighter
    /// is brought back rather than left dead in a scene with no one to revive it — and the log says so.</summary>
    private void OnPlayerDied()
    {
        GD.PushWarning("[MapPlaytest] the fighter died past the playtest's HP floor: brought back at the spawn.");
        Callable.From(() =>
        {
            if (_player != null && IsInstanceValid(_player)) ReturnToSpawn("died");
        }).CallDeferred();
    }

    private void BuildCanvas()
    {
        var canvas = new CanvasLayer { Name = "Canvas", Layer = -1 };
        var background = new ColorRect
        {
            Name = "Background",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = ColorFromHex(_document.Canvas?.Color, new Color("87CEEB")),
            AnchorRight = 1f,
            AnchorBottom = 1f,
        };
        canvas.AddChild(background);
        AddChild(canvas);
    }

    private void BuildPlaytestHint()
    {
        var hud = new CanvasLayer { Name = "PlaytestHud", Layer = 2 };
        var hint = new Label
        {
            Text = "PLAYTEST  ·  Esc: return to editor",
            Position = new Vector2(18f, 14f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hint.AddThemeColorOverride("font_color", Colors.White);
        hint.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.8f));
        hint.AddThemeConstantOverride("outline_size", 5);
        hud.AddChild(hint);

        // The statistics window (§7.1a). The Playtest shows no HUD, so the bottom-left corner is free:
        // the window rests in it (a scene with the HUD would rest it clear of the status cluster).
        _stats = new DamageStatsWindow { Name = "DamageStats", BottomClearance = DamageStatsWindow.EdgeMargin };
        _stats.PlacePuppetPressed += PlacePuppet;
        _stats.RemovePuppetPressed += RemovePuppet;
        hud.AddChild(_stats);
        AddChild(hud);
    }

    /// <summary>"Place puppet here": the one training puppet stands where the fighter's feet are (in the air
    /// if they are); pressed again, it moves there.</summary>
    public void PlacePuppet()
    {
        if (_player == null || !IsInstanceValid(_player)) return;
        Vector2 at = _player.Feet - new Vector2(0f, TrainingPuppet.FeetBelowMiddle);
        TrainingPuppet puppet = Puppet;
        if (puppet != null)
        {
            puppet.MoveTo(at);
        }
        else
        {
            puppet = new TrainingPuppet { Name = "TrainingPuppet", Position = _entities.ToLocal(at) };
            _entities.AddChild(puppet);
            _puppet = puppet;
        }
        _stats.Puppet = puppet;
    }

    /// <summary>"Remove puppet": the puppet leaves the map.</summary>
    public void RemovePuppet()
    {
        TrainingPuppet puppet = Puppet;
        _puppet = null;
        if (_stats != null) _stats.Puppet = null;
        puppet?.QueueFree();
    }

    private void BuildVisualMap()
    {
        foreach (MapLayerData layer in _document.Layers)
        {
            if (layer?.Role != MapLayerData.RoleBattlefield) continue;
            _battlefieldWidth = layer.GridW * MapGrid.PixelsPerCell;
            _battlefieldHeight = layer.GridH * MapGrid.PixelsPerCell;
        }

        // Presentation loops repeat every kind of artwork. Physics is built by the separate
        // fixed-world pass below, so a repeated cloud sprite never implies repeated collision.
        // Moving pieces (MapObjects.gdd §7) share one clock, which a Playtest starts at once.
        _motion = new MapObjectMotion();
        AddChild(_motion);
        _visualLayers.AddRange(MapVisualBuilder.Build(_document, _worldVisual, LogTag, _motion));
    }

    private void BuildPhysicsMap()
    {
        foreach (MapLayerData layer in _document.Layers)
        {
            if (layer?.Tiles == null) continue;
            bool isBattlefield = layer.Role == MapLayerData.RoleBattlefield;
            bool canBuildBattlefieldPhysics = isBattlefield && layer.Collision;
            bool canBuildFarviewSoftVolumes = layer.Role == MapLayerData.RoleFarview &&
                layer.Collision && !layer.Loop;

            foreach (PlacedTile tile in layer.Tiles)
            {
                if (!TileRegistry.TryGet(tile.DefId, out TileDef def))
                    continue;   // unknown ids were already reported by the visual pass

                bool canBuildSoftVolume = def.Category == TileCategory.SoftVolume &&
                    (canBuildBattlefieldPhysics || canBuildFarviewSoftVolumes);
                if (!canBuildBattlefieldPhysics && !canBuildSoftVolume) continue;
                if (def.Category == TileCategory.Hazard) continue;   // planned per layer below

                (float originX, float originY) = TilePlacement.Origin(tile, def);   // cell + nudge (§2.3)
                Vector2 origin = new(originX, originY);
                List<MapCollisionSpec> shapes = MapCollision.BuildSpecs(def, tile.FlipX);
                if (shapes.Count == 0) continue;

                switch (def.Category)
                {
                    case TileCategory.Ground when canBuildBattlefieldPhysics:
                        CreateStaticCollider("Ground", origin, shapes, Units.LayerGround, oneWay: false);
                        break;
                    case TileCategory.Platform when canBuildBattlefieldPhysics:
                        CreateStaticCollider("Platform", origin, shapes, Units.LayerPlatform, oneWay: true);
                        break;
                    case TileCategory.SoftVolume when canBuildSoftVolume:
                        SoftVolume volume = MapCollision.CreateSoftVolume(def, tile.FlipX, origin, shapes, LogTag);
                        if (volume != null) _physics.AddChild(volume);
                        break;
                }
            }

            if (!canBuildBattlefieldPhysics) continue;
            foreach (MapHazardPlacement placement in MapHazardFactory.Plan(layer.Tiles))
            {
                if (placement.Specs.Count == 0) continue;
                if (MapHazardFactory.IsEventTrigger(placement.Def))
                {
                    CreateTsunamiTrigger(placement);
                    continue;
                }
                Hazard hazard = MapHazardFactory.Create(placement, LogTag);
                if (hazard != null) _hazards.AddChild(hazard);
            }
        }

        // Objects and the map's bounds (MapObjects.gdd §5, §9): the very pass the arena runs.
        MapObjectPhysics.Build(_document, _physics, _hazards, LogTag, _motion);
        _motion.Start();
    }

    /// <summary>The map's motion clock (MapObjects.gdd §7), for checks.</summary>
    public MapObjectMotion Motion => _motion;

    private void CreateStaticCollider(string kind, Vector2 origin, IReadOnlyList<MapCollisionSpec> specs,
        int collisionLayer, bool oneWay)
    {
        var body = new StaticBody2D { Name = kind, Position = origin, CollisionMask = 0 };
        body.SetCollisionLayerValue(collisionLayer, true);
        _physics.AddChild(body);
        foreach (MapCollisionSpec spec in specs)
        {
            var shape = new CollisionShape2D { Shape = spec.Shape, Position = spec.Position, OneWayCollision = oneWay };
            body.AddChild(shape);
        }
    }

    /// <summary>An event-trigger tile (its def names the hazard it spawns in
    /// <c>Props["spawnHazard"]</c>): instantiate its scene and hand it to this playtest's
    /// environment controller, which owns the event's lifecycle.</summary>
    private void CreateTsunamiTrigger(MapHazardPlacement placement)
    {
        string scenePath = MapHazardFactory.SceneOf(placement.Def);
        PackedScene triggerScene = string.IsNullOrWhiteSpace(scenePath) ? null : ResourceLoader.Load<PackedScene>(scenePath);
        if (triggerScene == null)
        {
            GD.PushError($"MapPlaytest: trigger scene for '{placement.Def.Id}' is unavailable.");
            return;
        }

        Node instance = triggerScene.Instantiate();
        if (instance is not TsunamiTrigger trigger)
        {
            GD.PushWarning($"[MapPlaytest] no event controller is registered for trigger '{placement.Def.Id}'.");
            instance.Free();
            return;
        }

        Rect2 bounds = MapCollision.BoundsOf(placement.Specs);
        trigger.BoxSize = bounds.Size;
        trigger.Position = placement.Origin + bounds.GetCenter();
        trigger.SpawnPosition = new Vector2(
            Mathf.Max(_battlefieldWidth + Units.Px(8f), trigger.Position.X + Units.Px(8f)),
            trigger.Position.Y + bounds.Size.Y * 0.5f);
        _hazards.AddChild(trigger);
        _environment.RegisterTsunamiTrigger(trigger);
    }

    private void SpawnPomegraknight()
    {
        PackedScene scene = ResourceLoader.Load<PackedScene>(PomegraknightScenePath);
        if (scene == null)
        {
            GD.PushError("MapPlaytest: Pomegraknight scene is unavailable.");
            return;
        }

        _player = scene.Instantiate<CharacterController>();
        _player.Position = FindPlayerSpawn();
        _entities.AddChild(_player);

        // A tool, not a fight (§7.1a): hits and hazards land and count, but HP stops at 1. A left
        // click on the statistics window is the window's, not also a swing.
        _player.SetHpFloor(NoDeathFloorSource, 1f);
        _player.Died += OnPlayerDied;
        _player.UseControls(new PointerGuardedControls(PlayerControls.Instance, () => _stats != null && _stats.OwnsPointer));

        // Parallax must follow the camera's real rendered center, rather than the player
        // body (which diverges during smoothing and screen shake). The spawn is the authored
        // playtest anchor: all layers line up with their absolute tile positions there.
        Camera2D camera = _player.GetNodeOrNull<Camera2D>("Camera2D");
        if (camera == null)
        {
            GD.PushError("MapPlaytest: Pomegraknight is missing its Camera2D.");
            return;
        }
        camera.MakeCurrent();
        ConfigureCameraBounds(camera);
        foreach (MapParallaxLayer layer in _visualLayers)
            layer.SetAnchor(_player.GlobalPosition);
    }

    /// <summary>
    /// Replaces the prototype character scene's fixed Arena-sized camera limits with the
    /// authored Battlefield rectangle. Camera2D interprets these as its frame limits, so no
    /// extra inset/outset is applied here: the visible frame stays within the map and reaches
    /// the final map row rather than stopping at the old 720 px arena bottom.
    /// </summary>
    private void ConfigureCameraBounds(Camera2D camera)
    {
        if (_battlefieldWidth <= 0f || _battlefieldHeight <= 0f)
        {
            GD.PushError("MapPlaytest: cannot set camera bounds without a Battlefield layer.");
            return;
        }

        camera.LimitLeft = 0;
        camera.LimitTop = 0;
        camera.LimitRight = Mathf.CeilToInt(_battlefieldWidth);
        camera.LimitBottom = Mathf.CeilToInt(_battlefieldHeight);
    }

    private Vector2 FindPlayerSpawn()
    {
        // The same marker point a real run is handed (`CombatMapRuntime`): the spawn tile's
        // cell centre, a metre above its floor, moved by the tile's nudge.
        if (MapDocumentQueries.TryGetCharacterSpawnPoint(_document, out float spawnX, out float spawnY))
            return new Vector2(spawnX, spawnY);

        GD.PushWarning("[MapPlaytest] no battlefield Character Spawn; using the battlefield center.");
        return new Vector2(_battlefieldWidth * 0.5f, Units.Px(2f));
    }

    private static Color ColorFromHex(string hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string value = hex.Trim().TrimStart('#');
        if (value.Length != 6 && value.Length != 8) return fallback;
        if (!int.TryParse(value.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r) ||
            !int.TryParse(value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g) ||
            !int.TryParse(value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b)) return fallback;
        int a = 255;
        if (value.Length == 8 && !int.TryParse(value.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a)) return fallback;
        return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
    }
}
