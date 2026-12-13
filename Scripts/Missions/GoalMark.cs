using Godot;

namespace Fableland.Missions;

/// <summary>What a goal mark is: which pointer the HUD draws for it when it is off the screen.</summary>
public enum GoalMarkKind
{
    /// <summary>A wonder core to pick up (Collection).</summary>
    Core,
    /// <summary>The Condensed Wonder Core to defend (Protect).</summary>
    Protect,
    /// <summary>An objective to destroy (Destroy).</summary>
    Target,
    /// <summary>One of a wave's last foes (Slaughter).</summary>
    Foe,
    /// <summary>The boss (Boss).</summary>
    Boss,
}

/// <summary>
/// Where a mission's goal is on the field right now (the owner, 2026-12-13: "if the goal (wonder page, or
/// other goals) is out of the screen, show a pointer to it at the edge. The BOSS also needs a pointer").
/// A mission lists its marks (<see cref="Mission.CollectGoalMarks"/>); GameManager reads them every frame
/// and hands the HUD the ones in the player's own realm, as places on the screen. Missions never touch the HUD.
/// </summary>
/// <param name="Position">World px.</param>
/// <param name="Kind">What it is.</param>
/// <param name="FaceId">For a boss in a hero's body: whose faces it wears, so its pointer shows one. Else null.</param>
public readonly record struct GoalMark(Vector2 Position, GoalMarkKind Kind, string FaceId = null);
