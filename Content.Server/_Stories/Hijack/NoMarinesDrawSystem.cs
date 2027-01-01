using Content.Server._RMC14.Rules.DistressSignal;
using Content.Server.RoundEnd;
using Content.Shared._RMC14.Dropship;
using Content.Shared._RMC14.Rules;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Timing;

namespace Content.Server._Stories.Hijack;

public sealed class NoMarinesDrawSystem : EntitySystem
{
    [Dependency] private readonly CMDistressSignalRuleSystem _distressSignal = default!;
    [Dependency] private readonly SharedDropshipSystem _dropship = default!;
    [Dependency] private readonly RoundEndSystem _roundEnd = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DrawDelay = TimeSpan.FromMinutes(5);

    private TimeSpan _nextCheck;
    private TimeSpan? _emptyPlanetSince;
    private bool _marinesLanded;
    private bool _hijackStarted;

    public override void Initialize()
    {
        SubscribeLocalEvent<DropshipLandedOnPlanetEvent>(OnDropshipLandedOnPlanet);
        SubscribeLocalEvent<DropshipHijackStartEvent>(OnDropshipHijackStart);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnDropshipLandedOnPlanet(ref DropshipLandedOnPlanetEvent args)
    {
        _marinesLanded = true;
    }

    private void OnDropshipHijackStart(ref DropshipHijackStartEvent args)
    {
        _hijackStarted = true;
        _emptyPlanetSince = null;
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _marinesLanded = false;
        _hijackStarted = false;
        _emptyPlanetSince = null;
        _nextCheck = TimeSpan.Zero;
    }

    public override void Update(float frameTime)
    {
        if (!_marinesLanded || _hijackStarted)
            return;

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;

        if (!TryGetActiveAutoEndRule(out var activeRule))
        {
            _emptyPlanetSince = null;
            return;
        }

        if (HasDropshipInFlight() || _dropship.HasActiveOperationMarinesExceedingLimit())
        {
            _emptyPlanetSince = null;
            return;
        }

        _emptyPlanetSince ??= now;

        if (_distressSignal.HasActiveLandingZoneTurrets())
            return;

        if (now - _emptyPlanetSince.Value >= DrawDelay)
        {
            _emptyPlanetSince = null;
            _hijackStarted = true;

            if (activeRule.Result == null)
            {
                activeRule.Result = DistressSignalRuleResult.None;
                activeRule.CustomRoundEndMessage = "st-distress-signal-draw-no-marines";
            }

            _roundEnd.EndRound();
        }
    }

    private bool TryGetActiveAutoEndRule(out CMDistressSignalRuleComponent activeRule)
    {
        var rules = EntityQueryEnumerator<CMDistressSignalRuleComponent, ActiveGameRuleComponent>();
        while (rules.MoveNext(out _, out var rule, out _))
        {
            if (!rule.AutoEnd || rule.Result != null)
                continue;

            activeRule = rule;
            return true;
        }

        activeRule = null!;
        return false;
    }

    private bool HasDropshipInFlight()
    {
        var dropships = EntityQueryEnumerator<DropshipComponent, FTLComponent>();
        return dropships.MoveNext(out _, out _, out _);
    }
}
