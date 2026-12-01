/// <summary>
/// Where the guide's plate may show (Saleh 2026-12-01: the tutorial plate "stays on top of everything": over the black
/// fade between views, over the city and over the PC). Every tutorial step is an action at the desk, so the plate shows
/// at the desk only, and never while a view turns. Pure.
/// </summary>
public static class GuidePlateView
{
    /// <summary>
    /// True when the plate may show now. <paramref name="pcOpen"/>: the PC frame is the view (the plate shows there only
    /// for a step that points at the PC, <paramref name="pointsAtPc"/>). <paramref name="pcMoving"/>: the PC frame powers on
    /// or collapses. <paramref name="cityOn"/> and <paramref name="cityLanded"/>: the view turns to the city, or back, and has
    /// not come to rest at the desk. <paramref name="switchboardOpen"/>: the view is turned to the switchboard.
    /// </summary>
    public static bool Shows(bool pcOpen, bool pcMoving, bool pointsAtPc, bool cityOn, bool cityLanded, bool switchboardOpen) =>
        !pcMoving && !switchboardOpen && !cityOn && cityLanded && (!pcOpen || pointsAtPc);
}
