namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>The windowed half of <see cref="CleopastarCheck"/>: the real Arena, photographed.</summary>
public static class CleopastarCaptures
{
    public static Task Run(Node2D check, string shots, List<string> problems) => Task.CompletedTask;
}
