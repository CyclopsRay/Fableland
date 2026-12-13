namespace Fableland.Obstacles;

using Fableland.Data;

/// <summary>
/// The haunted bush (KingdomOfHorror.gdd §5.2a): the smallest of the haunted vine's family, a low thorny
/// clump. A vine a map makes 1 to 2 m long is this plant
/// (<see cref="HauntedVines.For"/>). Everything it does is the vine's; its numbers are its own file's
/// and its pictures its own.
/// </summary>
public partial class HauntedBush : HauntedVine
{
    public override VinePlant Plant => HauntedVineFamily.Bush;
}
