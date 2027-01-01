using Content.Shared._RMC14.Examine;
using Content.Shared._RMC14.IdentityManagement;
using Content.Shared.Examine;
using Content.Shared.Whitelist;

namespace Content.Shared._Stories.Callsign;

public sealed class CallsignSystem : EntitySystem
{
    [Dependency] private readonly EntityWhitelistSystem _whitelist = default!;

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

        if (HasComp<BlockIdExamineComponent>(args.Examiner))
            return;

        if (TryComp<FixedIdentityComponent>(ent, out var fixedIdentity) &&
            _whitelist.IsWhitelistPass(fixedIdentity.Whitelist, args.Examiner))
        {
            return;
        }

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
