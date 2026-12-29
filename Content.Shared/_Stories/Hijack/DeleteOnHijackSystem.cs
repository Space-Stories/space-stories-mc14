using Content.Shared._RMC14.Dropship;
using Robust.Shared.Network;

namespace Content.Shared._Stories.Hijack;

public sealed class DeleteOnHijackSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<DropshipHijackStartEvent>(OnDropshipHijackStart);
        SubscribeLocalEvent<DropshipHijackLandedEvent>(OnDropshipHijackLanded);
    }

    private void OnDropshipHijackStart(ref DropshipHijackStartEvent args)
    {
        if (_net.IsClient)
            return;

        DeleteMarkers(onStart: true);
    }

    private void OnDropshipHijackLanded(ref DropshipHijackLandedEvent args)
    {
        if (_net.IsClient)
            return;

        DeleteMarkers(onStart: false);
    }

    private void DeleteMarkers(bool onStart)
    {
        var query = EntityQueryEnumerator<DeleteOnHijackComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.OnStart == onStart)
                QueueDel(uid);
        }
    }
}
