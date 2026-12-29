using Content.Shared.Rejuvenate;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical;

public sealed partial class MedicalStatusSystem : EntitySystem
{
    private static readonly TimeSpan ProcessInterval = TimeSpan.FromSeconds(2);

    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<ChemEffectFlags> _expiredBuffer = new();
    private TimeSpan _nextProcessTime;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MedicalStatusComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnRejuvenate(Entity<MedicalStatusComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.EffectExpirations.Clear();
        ent.Comp.ChemEffects = ChemEffectFlags.None;
        ent.Comp.OpiateReceptorDeficiency = 0f;
        Dirty(ent);
    }

    public void GrantChemEffect(EntityUid mob, ChemEffectFlags effect, float durationSeconds, float opiateTolerance = 0f)
    {
        if (!_net.IsServer || effect == ChemEffectFlags.None)
            return;

        var comp = EnsureComp<MedicalStatusComponent>(mob);
        comp.EffectExpirations[effect] = _timing.CurTime + TimeSpan.FromSeconds(Math.Max(0.5f, durationSeconds));

        var prevFlags = comp.ChemEffects;
        var prevTol = comp.OpiateReceptorDeficiency;

        comp.ChemEffects |= effect;
        if (opiateTolerance > 0f)
            comp.OpiateReceptorDeficiency = Math.Clamp(comp.OpiateReceptorDeficiency + opiateTolerance, 0f, 0.8f);

        if (comp.ChemEffects != prevFlags || Math.Abs(comp.OpiateReceptorDeficiency - prevTol) > 0.0001f)
            Dirty(mob, comp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        if (curTime < _nextProcessTime)
            return;

        _nextProcessTime = curTime + ProcessInterval;

        var query = EntityQueryEnumerator<MedicalStatusComponent>();
        while (query.MoveNext(out var mob, out var comp))
        {
            var prevFlags = comp.ChemEffects;
            var prevTol = comp.OpiateReceptorDeficiency;

            if (comp.EffectExpirations.Count > 0)
            {
                _expiredBuffer.Clear();
                var activeFlags = ChemEffectFlags.None;

                foreach (var (flag, expiresAt) in comp.EffectExpirations)
                {
                    if (curTime >= expiresAt)
                        _expiredBuffer.Add(flag);
                    else
                        activeFlags |= flag;
                }

                foreach (var flag in _expiredBuffer)
                {
                    comp.EffectExpirations.Remove(flag);
                }

                comp.ChemEffects = activeFlags;
            }
            else if (comp.ChemEffects != ChemEffectFlags.None)
            {
                comp.ChemEffects = ChemEffectFlags.None;
            }

            if (comp.OpiateReceptorDeficiency > 0f)
                comp.OpiateReceptorDeficiency = Math.Max(0f, comp.OpiateReceptorDeficiency - 0.01f);

            if (comp.ChemEffects != prevFlags || Math.Abs(comp.OpiateReceptorDeficiency - prevTol) > 0.0001f)
                Dirty(mob, comp);
        }
    }
}
