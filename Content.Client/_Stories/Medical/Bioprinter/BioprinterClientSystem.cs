using Content.Shared._Stories.Medical.Bioprinter;

namespace Content.Client._Stories.Medical.Bioprinter;

public sealed partial class BioprinterClientSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BioprinterComponent, AfterAutoHandleStateEvent>(OnStateChanged);
    }

    private void OnStateChanged(Entity<BioprinterComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi<BioprinterBui>(ent.Owner, BioprinterUiKey.Key, out var bui))
            bui.Refresh();
    }
}
