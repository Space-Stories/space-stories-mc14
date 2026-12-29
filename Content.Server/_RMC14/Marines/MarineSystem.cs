using Content.Server.Access.Systems;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Marines.Dogtags;
using Content.Shared._Stories.Medical.Blood;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._RMC14.Marines;

public sealed partial class MarineSystem : SharedMarineSystem
{
    [Dependency] private BloodTypeSystem _bloodType = default!;
    [Dependency] private IdCardSystem _idCard = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;


    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MarineComponent, PlayerSpawnCompleteEvent>(OnPlayerSpawning);
    }

    private void OnPlayerSpawning(Entity<MarineComponent> ent, ref PlayerSpawnCompleteEvent args)
    {
        if (args.JobId is not { } jobId)
            return;

        if (!_prototypes.TryIndex<JobPrototype>(jobId, out var job) || !job.IsCM)
            return;

        SpriteSpecifier? icon = null;
        if (job.HasIcon && _prototypes.TryIndex(job.Icon, out var jobIcon))
            icon = jobIcon.Icon;

        MakeMarine(args.Mob, icon);

        if (!_idCard.TryFindIdCard(ent, out var card))
            return;

        card.Comp.OriginalOwner = ent.Owner;

        // Stories-NewMed-Start
        if (TryComp<TakeableTagsComponent>(card, out var tags) &&
            TryComp<BloodTypeComponent>(ent, out var blood))
        {
            tags.BloodType = _bloodType.FormatBloodType(blood.BloodType);
            Dirty(card, tags);
        }
        // Stories-NewMed-End
    }
}
