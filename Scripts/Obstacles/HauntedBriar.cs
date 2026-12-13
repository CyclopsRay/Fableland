namespace Fableland.Obstacles;

using Fableland.Data;

/// <summary>
/// The haunted briar (KingdomOfHorror.gdd §5.2a): the short one of the haunted vine's family, a leaning
/// stem that forks into three clawed branches. A vine a map makes over 2 and up to 4 m long is this plant
/// (<see cref="HauntedVines.For"/>). Everything it does is the vine's; its numbers are its own file's
/// and its pictures its own.
/// </summary>
public partial class HauntedBriar : HauntedVine
{
    public override VinePlant Plant => HauntedVineFamily.Briar;
}
