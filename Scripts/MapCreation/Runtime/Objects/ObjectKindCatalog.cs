namespace Fableland.MapCreation.Runtime;

using System.Runtime.CompilerServices;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// Tells the (Godot-free) <see cref="ObjectKindRegistry"/> where the kind files are —
/// <c>res://Assets/Objects</c> — as soon as the game's assembly loads, so every reader of a map
/// (builders, readiness, the catalogue, the editor, the checks) finds kinds without a boot order
/// to remember. Kinds are read from the project folder, as maps are (`CombatMapCatalog`).
/// </summary>
public static class ObjectKindCatalog
{
    public const string ResRoot = "res://Assets/Objects";

    // CA2255 warns libraries off module initializers; this is the game's own (application)
    // assembly, and the initializer only stores a lambda — nothing runs before Godot is up.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Install()
    {
        ObjectKindRegistry.RootProvider = () => ProjectSettings.GlobalizePath(ResRoot);
        ObjectKindRegistry.ProjectRootProvider = () => ProjectSettings.GlobalizePath("res://");
    }
#pragma warning restore CA2255

    /// <summary>Reads the kind files again (after the studio saved one).</summary>
    public static void Reload() => ObjectKindRegistry.Load(ProjectSettings.GlobalizePath(ResRoot));

    /// <summary>The folder the kind files are read from, absolute.</summary>
    public static string AbsoluteRoot => ProjectSettings.GlobalizePath(ResRoot);
}
