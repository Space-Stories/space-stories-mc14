using Content.Shared._Stories.Medical.BodyZones;

namespace Content.Shared._Stories.Medical.Targeting;

public sealed partial class TargetingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<SetTargetZoneEvent>(OnSetTargetZone);
    }

    private void OnSetTargetZone(SetTargetZoneEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        if (!Enum.IsDefined(msg.Zone))
            return;

        if (!TryComp<StoriesTargetingComponent>(user, out var targeting))
            return;

        if (targeting.SelectedZone == msg.Zone)
            return;

        targeting.SelectedZone = msg.Zone;
        Dirty(user, targeting);
    }
}
