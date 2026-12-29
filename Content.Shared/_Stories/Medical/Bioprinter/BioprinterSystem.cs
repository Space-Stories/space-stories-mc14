using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Bioprinter;

public sealed partial class BioprinterSystem : EntitySystem
{
    private static readonly ProtoId<StackPrototype> SteelStack = "CMSteel";
    private static readonly EntProtoId SteelSheetProto = "CMSheetMetal1";

    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stacks = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BioprinterComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<BioprinterComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<BioprinterComponent, BioprinterPrintMsg>(OnPrintMsg);
        SubscribeLocalEvent<BioprinterComponent, BioprinterEjectMsg>(OnEjectMsg);
    }

    private void OnExamined(Entity<BioprinterComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("st-bioprinter-examine", ("metal", ent.Comp.StoredMetal)));
    }

    private void OnInteractUsing(Entity<BioprinterComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<StackComponent>(args.Used, out var stack) || stack.StackTypeId != SteelStack)
            return;

        if (ent.Comp.StoredMetal >= ent.Comp.MaxMetal)
        {
            _popup.PopupClient(Loc.GetString("st-bioprinter-full"), ent.Owner, args.User);
            return;
        }

        args.Handled = true;
        if (!_net.IsServer)
            return;

        var sheetsNeeded = (ent.Comp.MaxMetal - ent.Comp.StoredMetal) / 100;
        if (sheetsNeeded <= 0)
            sheetsNeeded = 1;

        var count = Math.Min(sheetsNeeded, stack.Count);
        if (!_stacks.Use(args.Used, count))
            return;

        ent.Comp.StoredMetal = Math.Min(ent.Comp.MaxMetal, ent.Comp.StoredMetal + count * 100);
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString("st-bioprinter-insert-metal"), ent.Owner, args.User);
    }

    private void OnPrintMsg(Entity<BioprinterComponent> ent, ref BioprinterPrintMsg msg)
    {
        if (!_net.IsServer)
            return;

        if (ent.Comp.Working)
        {
            _popup.PopupEntity(Loc.GetString("st-bioprinter-busy"), ent.Owner);
            return;
        }

        EntProtoId? valid = null;
        foreach (var recipe in ent.Comp.Recipes)
        {
            if (recipe.Id == msg.ProtoId)
            {
                valid = recipe;
                break;
            }
        }

        if (valid == null)
            return;

        if (ent.Comp.StoredMetal < ent.Comp.MetalCost)
        {
            _popup.PopupEntity(Loc.GetString("st-bioprinter-no-metal"), ent.Owner);
            return;
        }

        ent.Comp.StoredMetal -= ent.Comp.MetalCost;
        ent.Comp.Working = true;
        ent.Comp.PrintingProto = valid.Value;
        ent.Comp.PrintEndTime = _timing.CurTime + ent.Comp.PrintDuration;
        Dirty(ent);
        _appearance.SetData(ent.Owner, BioprinterVisuals.Working, true);
    }

    private void OnEjectMsg(Entity<BioprinterComponent> ent, ref BioprinterEjectMsg msg)
    {
        if (!_net.IsServer)
            return;

        var sheets = ent.Comp.StoredMetal / 100;
        if (sheets <= 0)
            return;

        ent.Comp.StoredMetal -= sheets * 100;
        Dirty(ent);

        var coords = Transform(ent.Owner).Coordinates;
        var spawned = Spawn(SteelSheetProto, coords);
        _stacks.SetCount(spawned, sheets);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<BioprinterComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Working || curTime < comp.PrintEndTime)
                continue;

            if (comp.PrintingProto is { } proto)
                Spawn(proto, Transform(uid).Coordinates);

            comp.Working = false;
            comp.PrintingProto = null;
            Dirty(uid, comp);
            _appearance.SetData(uid, BioprinterVisuals.Working, false);
            _popup.PopupEntity(Loc.GetString("st-bioprinter-done"), uid, PopupType.Medium);
        }
    }
}
