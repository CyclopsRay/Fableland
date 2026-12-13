using System;
using Godot;

/// <summary>
/// Another controller with Attack taken away while a window holds the pointer: the mouse's left button is
/// Attack, so a click on a window over the fight (the editor Playtest's statistics window, its buttons, its
/// title bar) would also be a swing — and a swing beside the puppet would land in the very numbers the
/// window shows. <c>pointerTaken</c> says when the press is the window's. Orchestration installs
/// it (<see cref="CharacterController.UseControls"/>), as it installs <see cref="MirroredControls"/>; the kit
/// never knows. Every other button, the aim and the jump's hold pass through untouched.
/// </summary>
public sealed class PointerGuardedControls : ICharacterControls
{
    private readonly ICharacterControls _inner;
    private readonly Func<bool> _pointerTaken;

    public PointerGuardedControls(ICharacterControls inner, Func<bool> pointerTaken)
    {
        _inner = inner ?? PlayerControls.Instance;
        _pointerTaken = pointerTaken;
    }

    /// <summary>The controller it guards.</summary>
    public ICharacterControls Inner => _inner;

    private bool Taken(ControlAction action) => action == ControlAction.Attack && _pointerTaken != null && _pointerTaken();

    public bool Held(ControlAction action) => !Taken(action) && _inner.Held(action);
    public bool JustPressed(ControlAction action) => !Taken(action) && _inner.JustPressed(action);
    public bool JustReleased(ControlAction action) => !Taken(action) && _inner.JustReleased(action);
    public Vector2 AimPoint(Node2D body) => _inner.AimPoint(body);
    public float FacingHint => _inner.FacingHint;
    public bool ReleaseCutsJump => _inner.ReleaseCutsJump;
}
