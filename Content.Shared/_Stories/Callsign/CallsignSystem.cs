using Content.Shared.Examine;

namespace Content.Shared._Stories.Callsign;

public sealed class CallsignSystem : EntitySystem
{
    public override void Initialize()
    {
        SubscribeLocalEvent<CallsignComponent, ExaminedEvent>(OnExamined);
    }

    public void SetCallsign(EntityUid uid, string callsign, bool isColonist, string colonyId)
    {
        var comp = EnsureComp<CallsignComponent>(uid);
        comp.Callsign = callsign;
        comp.IsColonist = isColonist;
        comp.ColonyId = colonyId;
        Dirty(uid, comp);
    }

    private void OnExamined(Entity<CallsignComponent> ent, ref ExaminedEvent args)
    {
        if (string.IsNullOrWhiteSpace(ent.Comp.Callsign))
            return;

        if (ent.Comp.IsColonist)
        {
            if (!TryComp(args.Examiner, out CallsignComponent? examinerComp) ||
                !examinerComp.IsColonist ||
                string.IsNullOrEmpty(ent.Comp.ColonyId) ||
                examinerComp.ColonyId != ent.Comp.ColonyId)
            {
                return;
            }
        }

        var locId = ent.Comp.IsColonist ? "st-callsign-examine-colonist" : "st-callsign-examine-marine";
        args.PushMarkup(Loc.GetString(locId, ("callsign", ent.Comp.Callsign)));
    }
}
