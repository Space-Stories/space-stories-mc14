using Content.Shared._RMC14.Xenonids.Gorilla;
using Content.Shared.Hands;
using Robust.Client.GameObjects;

namespace Content.Client._RMC14.Xenonids.Gorilla;

public sealed class XenoGorillaHeldVisualSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprites = default!;

    private const string HeldLayer = "gorilla-held-item";

    public override void Initialize()
    {
        SubscribeLocalEvent<XenoGorillaHeldComponent, DidEquipHandEvent>(OnHeldEquipped);
        SubscribeLocalEvent<XenoGorillaHeldComponent, DidUnequipHandEvent>(OnHeldUnequipped);
        SubscribeLocalEvent<XenoGorillaHeldComponent, AfterAutoHandleStateEvent>(OnHeldState);
        SubscribeLocalEvent<XenoGorillaHeldComponent, ComponentShutdown>(OnHeldShutdown);
    }

    private void OnHeldEquipped(Entity<XenoGorillaHeldComponent> ent, ref DidEquipHandEvent args)
    {
        Refresh(ent);
    }

    private void OnHeldUnequipped(Entity<XenoGorillaHeldComponent> ent, ref DidUnequipHandEvent args)
    {
        if (args.Unequipped == ent.Comp.Held)
            Remove(ent);
    }

    private void OnHeldState(Entity<XenoGorillaHeldComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    private void OnHeldShutdown(Entity<XenoGorillaHeldComponent> ent, ref ComponentShutdown args)
    {
        Remove(ent);
    }

    private void Refresh(Entity<XenoGorillaHeldComponent> ent)
    {
        if (!TryComp(ent.Owner, out SpriteComponent? sprite))
            return;

        if (!ent.Comp.InHand || !TryComp(ent.Comp.Held, out SpriteComponent? heldSprite))
        {
            Remove(ent);
            return;
        }

        for (var i = 0; _sprites.TryGetLayer((ent.Comp.Held, heldSprite), i, out var source, logMissing: false); i++)
        {
            if (!source.Visible || source.Blank)
                continue;

            var layer = _sprites.LayerMapReserve((ent.Owner, sprite), HeldLayer);
            if (source.State.IsValid && source.ActualRsi is { } rsi)
            {
                if (_sprites.LayerGetEffectiveRsi((ent.Owner, sprite), layer) != rsi ||
                    _sprites.LayerGetRsiState((ent.Owner, sprite), layer) != source.State)
                    _sprites.LayerSetRsi((ent.Owner, sprite), layer, rsi, source.State);
            }
            else
                _sprites.LayerSetTexture((ent.Owner, sprite), layer, source.Texture);

            _sprites.LayerSetScale((ent.Owner, sprite), layer, heldSprite.Scale * source.Scale);
            _sprites.LayerSetVisible((ent.Owner, sprite), layer, true);
            return;
        }

        Remove(ent);
    }

    private void Remove(Entity<XenoGorillaHeldComponent> ent)
    {
        if (TryComp(ent.Owner, out SpriteComponent? sprite))
            _sprites.RemoveLayer((ent.Owner, sprite), HeldLayer, logMissing: false);
    }
}
