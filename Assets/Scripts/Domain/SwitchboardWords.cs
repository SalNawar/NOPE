/// <summary>
/// The switchboard's printed words (world_source.json ui.strings; the worded
/// ones translated in every culture's table, tier Flavour; the bonus, a
/// number and the wallet's word, tier Full): the day-1 hint card, the
/// modules' little displays and the departure's tally. The view prints a
/// key's words only once Generate World has put them in the tables (a
/// missing key prints nothing, never the key).
/// </summary>
public static class SwitchboardWords
{
    /// <summary>The day-1 hint card pinned to the board.</summary>
    public const string Hint = "switchboard.hint";

    /// <summary>The how-to card's head on the Stargate dialer while no call waits (all day 1).</summary>
    public const string HintDial = "switchboard.hint.dial";

    /// <summary>The legend plate's name for the point of origin (the Bureau's hourglass; the nations and eras print their own names).</summary>
    public const string LegendOrigin = "switchboard.legend.origin";

    /// <summary>A module's display when its cords are in and MASTER waits.</summary>
    public const string Pull = "switchboard.display.pull";

    /// <summary>A module's display when its route is locked in but no power cord is in it.</summary>
    public const string Power = "switchboard.display.power";

    /// <summary>A module's display when its route is open and nobody has left yet.</summary>
    public const string Open = "switchboard.display.open";

    /// <summary>A module's display after its group left (the connection stays until it is cleared).</summary>
    public const string Done = "switchboard.display.done";

    /// <summary>A module's display while its fuse is popped.</summary>
    public const string Fuse = "switchboard.display.fuse";

    /// <summary>A module's display while it is not in service today.</summary>
    public const string Closed = "switchboard.display.closed";

    /// <summary>A dial's display when it needs the ring turned to a calling nation (the step guidance, a wrong pull).</summary>
    public const string NeedRing = "switchboard.display.needRing";

    /// <summary>A dial's display when it needs the era under the top mark.</summary>
    public const string NeedEra = "switchboard.display.needEra";

    /// <summary>A dial's display when it needs cells seated to the mark.</summary>
    public const string NeedCells = "switchboard.display.needCells";

    /// <summary>A dial's display when all is set and MASTER waits (the step guidance).</summary>
    public const string NeedMaster = "switchboard.display.needMaster";

    /// <summary>The how-to card's head while a call waits ({0}: the calling nation's name).</summary>
    public const string HowToCalls = "switchboard.howto.calls";

    /// <summary>The how-to card's step 1: the nation under the top mark.</summary>
    public const string HowToPlace = "switchboard.howto.place";

    /// <summary>The how-to card's step 2: the era under the top mark.</summary>
    public const string HowToEra = "switchboard.howto.era";

    /// <summary>The how-to card's step 3: the cells.</summary>
    public const string HowToCells = "switchboard.howto.cells";

    /// <summary>The how-to card's step 4: MASTER.</summary>
    public const string HowToMaster = "switchboard.howto.master";

    /// <summary>The tally rising from a module as its group leaves ({0}: how many).</summary>
    public const string Sent = "switchboard.sent";

    /// <summary>The group bonus rising after it ({0}: the amount, {1}: the wallet's short word).</summary>
    public const string Bonus = "switchboard.bonus";

    /// <summary>Every key above (the tests check each is in ui.strings).</summary>
    public static readonly string[] All = { Hint, HintDial, LegendOrigin, Pull, Power, Open, Done, Fuse, Closed, NeedRing, NeedEra, NeedCells, NeedMaster, HowToCalls, HowToPlace, HowToEra, HowToCells, HowToMaster, Sent, Bonus };
}
