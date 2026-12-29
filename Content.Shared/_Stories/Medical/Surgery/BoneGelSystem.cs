using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Surgery;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StoriesBoneGelComponent : Component
{
    [DataField, AutoNetworkedField]
    public int RemainingGel = 100;

    [DataField, AutoNetworkedField]
    public int MaxGel = 100;

    [DataField, AutoNetworkedField]
    public int UseCost = 5;

    [DataField, AutoNetworkedField]
    public bool Unlimited;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GelRefillerComponent : Component;

[Serializable, NetSerializable]
public sealed partial class BoneGelRefillDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum BoneGelVisuals : byte
{
    Level,
}

[Serializable, NetSerializable]
public enum BoneGelLevel : byte
{
    Empty,
    Low,
    Med,
    High,
    Full,
}

public sealed partial class BoneGelSystem : EntitySystem
{
    private const string PingSound = "/Audio/Machines/ping.ogg";

    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StoriesBoneGelComponent, MapInitEvent>(OnGelMapInit);
        SubscribeLocalEvent<StoriesBoneGelComponent, ExaminedEvent>(OnGelExamined);
        SubscribeLocalEvent<GelRefillerComponent, InteractUsingEvent>(OnRefillerInteractUsing);
        SubscribeLocalEvent<GelRefillerComponent, BoneGelRefillDoAfterEvent>(OnRefillDoAfter);
    }

    private void OnGelMapInit(Entity<StoriesBoneGelComponent> ent, ref MapInitEvent args)
    {
        UpdateGelVisuals(ent);
    }

    private void OnGelExamined(Entity<StoriesBoneGelComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Unlimited)
            return;

        args.PushMarkup(Loc.GetString("st-bonegel-examine", ("percent", ent.Comp.RemainingGel)));
    }

    public bool TryUseGel(EntityUid gelUid, int? costOverride = null)
    {
        if (!TryComp<StoriesBoneGelComponent>(gelUid, out var gel))
            return true;

        if (gel.Unlimited)
            return true;

        var cost = costOverride ?? gel.UseCost;
        if (gel.RemainingGel < cost)
            return false;

        gel.RemainingGel = Math.Max(0, gel.RemainingGel - cost);
        Dirty(gelUid, gel);
        UpdateGelVisuals((gelUid, gel));
        return true;
    }

    private void OnRefillerInteractUsing(Entity<GelRefillerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<StoriesBoneGelComponent>(args.Used, out var gel))
            return;

        if (gel.Unlimited || gel.RemainingGel >= gel.MaxGel)
        {
            _popup.PopupClient(Loc.GetString("st-gel-refiller-full"), ent.Owner, args.User);
            return;
        }

        args.Handled = true;
        StartRefillDoAfter(args.User, ent.Owner, args.Used);
    }

    private void StartRefillDoAfter(EntityUid user, EntityUid refiller, EntityUid gel)
    {
        var ev = new BoneGelRefillDoAfterEvent();
        var doAfterArgs = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(1), ev, refiller, refiller, gel)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };
        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnRefillDoAfter(Entity<GelRefillerComponent> ent, ref BoneGelRefillDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } gelUid)
            return;

        if (!TryComp<StoriesBoneGelComponent>(gelUid, out var gel))
            return;

        args.Handled = true;
        if (!_net.IsServer)
            return;

        gel.RemainingGel = Math.Clamp(gel.RemainingGel + 10, 0, gel.MaxGel);
        Dirty(gelUid, gel);
        UpdateGelVisuals((gelUid, gel));
        _audio.PlayPvs(PingSound, ent.Owner);
        _popup.PopupEntity(Loc.GetString("st-gel-refiller-step", ("percent", gel.RemainingGel)), ent.Owner, args.User);

        if (gel.RemainingGel < gel.MaxGel)
            StartRefillDoAfter(args.User, ent.Owner, gelUid);
    }

    private void UpdateGelVisuals(Entity<StoriesBoneGelComponent> ent)
    {
        var level = ent.Comp.RemainingGel switch
        {
            >= 76 => BoneGelLevel.Full,
            >= 51 => BoneGelLevel.High,
            >= 26 => BoneGelLevel.Med,
            >= 5 => BoneGelLevel.Low,
            _ => BoneGelLevel.Empty,
        };
        _appearance.SetData(ent.Owner, BoneGelVisuals.Level, level);
    }
}
