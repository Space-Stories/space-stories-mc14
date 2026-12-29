using Content.Shared._RMC14.Medical.Stasis;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.Body.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Rejuvenate;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Bleeding;

public sealed partial class BleedingSystem : EntitySystem
{
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const float BloodDurationMultiplier = 2.5f;
    private const float BloodLossDivider = 80f;
    private const float BloodAddPenalty = 1.5f;
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ActiveBleedingComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnRejuvenate(Entity<ActiveBleedingComponent> ent, ref RejuvenateEvent args)
    {
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (TryComp(limb, out LimbBleedingComponent? bleed))
            {
                bleed.ExternalLoss = 0f;
                bleed.ExternalDuration = 0f;
                bleed.ExternalBuffer = 0f;
                bleed.TickCounter = 0;
                bleed.InternalLoss = 0f;
                Dirty(limb, bleed);
            }
        }

        RemCompDeferred<ActiveBleedingComponent>(ent);
    }

    public void AddExternalBleeding(EntityUid body, Entity<LimbDamageComponent> limb, float damage)
    {
        if (damage <= 0f || (limb.Comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0)
            return;

        var bleed = EnsureComp<LimbBleedingComponent>(limb);
        if (bleed.ExternalLoss > 0f)
        {
            bleed.ExternalDuration += damage * (BloodDurationMultiplier / BloodAddPenalty);
            bleed.ExternalLoss += damage / (BloodLossDivider * BloodAddPenalty);
        }
        else
        {
            bleed.ExternalDuration = damage * BloodDurationMultiplier;
            bleed.ExternalLoss = damage / BloodLossDivider;
        }

        Dirty(limb, bleed);
        EnsureActiveMarker(body);
    }

    public void AddInternalBleeding(EntityUid body, Entity<LimbDamageComponent> limb, float damage = 40f)
    {
        if ((limb.Comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0)
            return;

        if (!limb.Comp.CanBleedInternally)
        {
            AddExternalBleeding(body, limb, damage);
            return;
        }

        var bleed = EnsureComp<LimbBleedingComponent>(limb);
        if (bleed.InternalLoss > 0f)
            bleed.InternalLoss += 30f / (BloodLossDivider * BloodAddPenalty);
        else
            bleed.InternalLoss = damage / BloodLossDivider;

        Dirty(limb, bleed);
        EnsureActiveMarker(body);
    }

    public void StopExternalBleeding(EntityUid limbUid)
    {
        if (!TryComp(limbUid, out LimbBleedingComponent? bleed))
            return;

        bleed.ExternalLoss = 0f;
        bleed.ExternalDuration = 0f;
        bleed.ExternalBuffer = 0f;
        bleed.TickCounter = 0;
        Dirty(limbUid, bleed);
    }

    public void StopInternalBleeding(EntityUid limbUid)
    {
        if (!TryComp(limbUid, out LimbBleedingComponent? bleed))
            return;

        bleed.InternalLoss = 0f;
        Dirty(limbUid, bleed);
    }

    public void ReduceInternalBleeding(EntityUid limbUid, float amount)
    {
        if (amount <= 0f || !TryComp(limbUid, out LimbBleedingComponent? bleed) || bleed.InternalLoss <= 0f)
            return;

        bleed.InternalLoss = Math.Max(0f, bleed.InternalLoss - amount);
        Dirty(limbUid, bleed);
    }

    public bool IsBleeding(EntityUid body)
    {
        _localizedBody.GetLimbs(body, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (TryComp(limb, out LimbBleedingComponent? bleed) && (bleed.ExternalLoss > 0f || bleed.InternalLoss > 0f))
                return true;
        }

        return false;
    }

    public bool IsBleedingExternal(EntityUid body)
    {
        _localizedBody.GetLimbs(body, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (TryComp(limb, out LimbBleedingComponent? bleed) && bleed.ExternalLoss > 0f)
                return true;
        }

        return false;
    }

    public bool IsBleedingInternal(EntityUid body)
    {
        _localizedBody.GetLimbs(body, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (TryComp(limb, out LimbBleedingComponent? bleed) && bleed.InternalLoss > 0f)
                return true;
        }

        return false;
    }

    private void EnsureActiveMarker(EntityUid body)
    {
        if (!HasComp<ActiveBleedingComponent>(body))
        {
            var active = AddComp<ActiveBleedingComponent>(body);
            active.NextUpdate = _timing.CurTime + UpdateInterval;
            Dirty(body, active);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ActiveBleedingComponent>();
        while (query.MoveNext(out var uid, out var active))
        {
            if (curTime < active.NextUpdate)
                continue;

            active.NextUpdate = curTime + UpdateInterval;

            if (HasComp<CMInStasisComponent>(uid))
                continue;

            if (_bloodstream.GetBloodLevelPercentage(uid) <= 0f)
            {
                RemCompDeferred<ActiveBleedingComponent>(uid);
                continue;
            }

            var rateMult = _mobState.IsDead(uid) ? 0.5f : 1f;

            var anyActive = false;
            _localizedBody.GetLimbs(uid, _limbBuffer);
            foreach (var limb in _limbBuffer)
            {
                if (!TryComp(limb, out LimbBleedingComponent? bleed))
                    continue;

                if (bleed.ExternalLoss > 0f)
                {
                    var extEv = new BleedAttemptEvent(false);
                    RaiseLocalEvent(uid, ref extEv);
                    if (!extEv.Cancelled)
                    {
                        bleed.ExternalBuffer += bleed.ExternalLoss * rateMult;
                        bleed.ExternalDuration = Math.Max(0f, bleed.ExternalDuration - 1f);
                        bleed.TickCounter++;

                        if (bleed.TickCounter >= 3)
                        {
                            bleed.TickCounter = 0;
                            if (bleed.ExternalBuffer > 0f)
                            {
                                _bloodstream.TryModifyBloodLevel(uid, FixedPoint2.New(-bleed.ExternalBuffer));
                                var tickEv = new BleedTickEvent(bleed.ExternalBuffer, false);
                                RaiseLocalEvent(uid, ref tickEv);
                                bleed.ExternalBuffer = 0f;
                            }
                        }

                        if (bleed.ExternalDuration <= 0f)
                        {
                            bleed.ExternalLoss = 0f;
                            bleed.ExternalBuffer = 0f;
                        }
                    }

                    if (bleed.ExternalLoss > 0f)
                        anyActive = true;

                    Dirty(limb, bleed);
                }

                if (bleed.InternalLoss > 0f)
                {
                    var intEv = new BleedAttemptEvent(true);
                    RaiseLocalEvent(uid, ref intEv);
                    if (!intEv.Cancelled)
                    {
                        var intLoss = bleed.InternalLoss * rateMult;
                        _bloodstream.TryModifyBloodLevel(uid, FixedPoint2.New(-intLoss));
                        var tickEv = new BleedTickEvent(intLoss, true);
                        RaiseLocalEvent(uid, ref tickEv);
                    }

                    anyActive = true;
                    Dirty(limb, bleed);
                }
            }

            if (!anyActive)
                RemCompDeferred<ActiveBleedingComponent>(uid);
            else
                Dirty(uid, active);
        }
    }
}
