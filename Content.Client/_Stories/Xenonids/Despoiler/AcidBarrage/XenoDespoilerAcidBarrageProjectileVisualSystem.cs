using Content.Shared._Stories.Xenonids.Despoiler;
using Robust.Client.GameObjects;

namespace Content.Client._Stories.Xenonids.Despoiler;

public sealed class XenoDespoilerAcidBarrageProjectileVisualSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<StoriesXenoDespoilerAcidBarrageProjectileComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<StoriesXenoDespoilerAcidBarrageProjectileComponent, AfterAutoHandleStateEvent>(OnState);
    }

    private void OnStartup(EntityUid uid, StoriesXenoDespoilerAcidBarrageProjectileComponent comp, ComponentStartup args)
    {
        Apply(uid, comp);
    }

    private void OnState(EntityUid uid, StoriesXenoDespoilerAcidBarrageProjectileComponent comp, ref AfterAutoHandleStateEvent args)
    {
        Apply(uid, comp);
    }

    private void Apply(EntityUid uid, StoriesXenoDespoilerAcidBarrageProjectileComponent comp)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;
        _sprite.SetScale((uid, sprite), comp.Scale);
    }
}
