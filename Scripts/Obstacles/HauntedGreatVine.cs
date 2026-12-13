namespace Fableland.Obstacles;

using Fableland.Data;

/// <summary>
/// The great haunted vine (KingdomOfHorror.gdd §5.2a): the tallest of the haunted vine's family, a straight
/// pillar of three twisted stems. A vine a map makes over 7 and up to 12 m long is this plant
/// (<see cref="HauntedVines.For"/>). Everything it does is the vine's; its numbers are its own file's
/// and its pictures its own.
/// </summary>
public partial class HauntedGreatVine : HauntedVine
{
    public override VinePlant Plant => HauntedVineFamily.GreatVine;
}
