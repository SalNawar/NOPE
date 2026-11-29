using UnityEngine;

/// <summary>
/// Departures: an accepted traveller's portal announced for the hall.
/// Carved out of GameManager.cs by FLOW (pure move; FIX_PLAN_v2 FLOW delta,
/// R7 PHASEB LEASES.md). Phase B holder: PORTALS.
/// </summary>
public sealed partial class GameManager
{
    /// <summary>Raised when an accepted traveller leaves, with the portal they leave through (PortalDay.DepartureFor; the hall's rings pulse it, VX4).</summary>
    public event System.Action<int> Departed;

    /// <summary>The portal the decided traveller leaves through (0: none; denied, or no portals): the figure walks to its ring (TravellerView.Leave).</summary>
    private int _departurePortal;

    /// <summary>An accepted traveller leaves through today's portal for them (the displaced by the Return Gate once repaired, else 01; a citizen by the open route to their destination, else 01): the portal is announced for the hall's pulse; none when the hall has no portals.</summary>
    private void AnnounceDeparture(CaseInstance inst)
    {
        _departurePortal = 0;
        if (_today == null || inst.claimedNation == null || inst.claimedEra == null)
            return;
        int portal = _today.Portals.DepartureFor(new PlaceRef(inst.claimedNation.id, inst.claimedEra.id), inst.kind == TravellerKind.Displaced);
        if (portal <= 0)
            return;
        _departurePortal = portal;
        Debug.Log($"[GameManager] Case {_activeCaseIndex1Based} leaves through portal {PortalText.Number(portal)}.");
        WearPortal(portal);
        Departed?.Invoke(portal);
    }

    /// <summary>
    /// A use wears the portal (gameplay-progression-23): above the config's limit the use may fail,
    /// a stability loss at the config's rate; the draw is seeded by the run, the day, the case and the
    /// portal, so a reload repeats it. The Front portal (no repair) never wears, nor one whose repair is not owned.
    /// </summary>
    private void WearPortal(int portal)
    {
        PortalRoute route = default;
        foreach (PortalRoute p in _today.Portals.Portals)
            if (p.Number == portal)
                route = p;
        if (!route.Wears || _gameConfig == null)
            return;

        string key = PortalWear.Key(portal);
        int wear = _worldState.GetCounter(key);
        var rng = new SeededRandom(Seeds.Mix(Seeds.ForCase(Seeds.Day(_worldState.runSeed, _worldState.day), _activeCaseIndex1Based), portal));
        if (PortalWear.Mistake(wear, _gameConfig.portalWearLimit, _gameConfig.portalMistakePercentPerUse, _gameConfig.portalMistakeCap, rng))
        {
            float before = _worldState.timelineStability;
            _worldState.timelineStability = StabilityRules.Apply(before, -_gameConfig.portalMistakePoints, _gameConfig.stabilityChangeRate);
            if (_ledger != null)
                _ledger.portalFaults++;
            Debug.Log($"[GameManager] Portal {PortalText.Number(portal)} failed a use at wear {wear}: stability {before:0.00}->{_worldState.timelineStability:0.00}.");
        }
        _worldState.AddCounter(key, 1);
    }
}
