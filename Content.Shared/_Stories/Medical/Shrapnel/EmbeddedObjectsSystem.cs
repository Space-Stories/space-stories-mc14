using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.Blood;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.Shrapnel;

public sealed partial class EmbeddedObjectsSystem : EntitySystem
{
    private const string EmbeddedContainerId = "st_embedded";
    private const int MaxEmbeddedPerLimb = 5;
    private static readonly EntProtoId ShrapnelProto = "STShrapnel";

    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly List<Entity<LimbDamageComponent>> _candidateBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LocalizedBodyComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<BloodTypeComponent, LimbDamagedEvent>(OnLimbDamaged);
        SubscribeLocalEvent<ProjectileComponent, ProjectileHitEvent>(OnProjectileHit);
    }

    private void OnProjectileHit(Entity<ProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (!_net.IsServer || !HasComp<LocalizedBodyComponent>(args.Target))
            return;

        var totalDamage = args.Damage.GetTotal();
        var protoId = MetaData(ent.Owner).EntityPrototype?.ID ?? string.Empty;
        var isShrapnelLike = protoId.Contains("Shrapnel", StringComparison.OrdinalIgnoreCase) ||
                             protoId.Contains("Frag", StringComparison.OrdinalIgnoreCase) ||
                             protoId.Contains("Pellet", StringComparison.OrdinalIgnoreCase) ||
                             protoId.Contains("Flechette", StringComparison.OrdinalIgnoreCase) ||
                             protoId.Contains("Spike", StringComparison.OrdinalIgnoreCase);

        var chance = isShrapnelLike
            ? (totalDamage >= FixedPoint2.New(10) ? 0.55f : 0.40f)
            : (totalDamage >= FixedPoint2.New(15) ? 0.15f : 0f);

        if (chance <= 0f || !_random.Prob(chance))
            return;

        Entity<LimbDamageComponent> targetLimb = default;
        var found = false;
        if (args.Shooter is { } shooter &&
            TryComp<StoriesTargetingComponent>(shooter, out var targeting) &&
            _localizedBody.TryGetLimb(args.Target, targeting.SelectedZone, out var targeted) &&
            (targeted.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.Robot)) == 0)
        {
            targetLimb = targeted;
            found = true;
        }

        if (!found)
        {
            _limbBuffer.Clear();
            _candidateBuffer.Clear();
            _localizedBody.GetLimbs(args.Target, _limbBuffer);
            foreach (var limb in _limbBuffer)
            {
                if ((limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.Robot)) == 0)
                    _candidateBuffer.Add(limb);
            }

            if (_candidateBuffer.Count == 0)
                return;

            targetLimb = _random.Pick(_candidateBuffer);
        }

        TrySpawnAndEmbed(args.Target, targetLimb);
    }

    private void OnLimbDamaged(Entity<BloodTypeComponent> ent, ref LimbDamagedEvent args)
    {
        if (!_net.IsServer)
            return;

        var limb = args.Limb;
        if ((limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.Robot)) != 0)
            return;

        var chance = 0f;
        if (args.Context.Sharp && args.BruteDelta >= FixedPoint2.New(12))
            chance = 0.20f;
        else if (args.Context.Edge && args.BruteDelta >= FixedPoint2.New(18))
            chance = 0.12f;

        if (chance <= 0f || !_random.Prob(chance))
            return;

        TrySpawnAndEmbed(ent.Owner, limb);
    }

    private void TrySpawnAndEmbed(EntityUid body, Entity<LimbDamageComponent> limb)
    {
        if (TryComp<EmbeddedObjectsComponent>(limb, out var existing) && existing.Items.Count >= MaxEmbeddedPerLimb)
            return;

        var shrapnel = Spawn(ShrapnelProto, Transform(body).Coordinates);
        if (!EmbedItem(body, limb, shrapnel))
            QueueDel(shrapnel);
    }

    public bool EmbedItem(EntityUid body, Entity<LimbDamageComponent> limb, EntityUid item)
    {
        if (!_net.IsServer)
            return false;

        var container = _container.EnsureContainer<Container>(limb, EmbeddedContainerId);
        if (!_container.Insert(item, container))
            return false;

        var comp = EnsureComp<EmbeddedObjectsComponent>(limb);
        if (!comp.Items.Contains(item))
            comp.Items.Add(item);
        Dirty(limb.Owner, comp);

        _popup.PopupEntity(Loc.GetString("st-shrapnel-embedded"), body, PopupType.MediumCaution);
        return true;
    }

    public bool TryYankEmbedded(EntityUid body, Entity<LimbDamageComponent> limb, EntityUid user, EntityUid item)
    {
        if (!_net.IsServer)
            return false;

        if (!RemoveInternal(limb, item, body))
            return false;

        _localizedDamage.ApplyLimbDamage(body, limb, 10, FixedPoint2.Zero);

        if (_random.Prob(0.20f))
            _bleeding.AddInternalBleeding(body, limb, 30f);

        _popup.PopupEntity(Loc.GetString("st-shrapnel-yanked"), body, user, PopupType.MediumCaution);
        return true;
    }

    public bool RemoveEmbeddedClean(Entity<LimbDamageComponent> limb, EntityUid item, EntityUid dropTarget)
    {
        if (!_net.IsServer)
            return false;

        return RemoveInternal(limb, item, dropTarget);
    }

    private bool RemoveInternal(Entity<LimbDamageComponent> limb, EntityUid item, EntityUid dropTarget)
    {
        if (!TryComp<EmbeddedObjectsComponent>(limb, out var comp) || !comp.Items.Contains(item))
            return false;

        if (_container.TryGetContainer(limb, EmbeddedContainerId, out var container))
            _container.Remove(item, container, force: true);

        comp.Items.Remove(item);
        if (comp.Items.Count == 0)
            RemComp<EmbeddedObjectsComponent>(limb);
        else
            Dirty(limb.Owner, comp);

        _transform.SetCoordinates(item, Transform(dropTarget).Coordinates);
        return true;
    }

    private void OnGetVerbs(Entity<LocalizedBodyComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);

        Entity<LimbDamageComponent>? targetLimb = null;
        EntityUid? firstItem = null;

        foreach (var limb in _limbBuffer)
        {
            if (TryComp<EmbeddedObjectsComponent>(limb, out var embedded) && embedded.Items.Count > 0)
            {
                targetLimb = limb;
                firstItem = embedded.Items[0];
                break;
            }
        }

        if (targetLimb == null || firstItem == null)
            return;

        var limbRef = targetLimb.Value;
        var itemRef = firstItem.Value;
        var user = args.User;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("st-shrapnel-yank-verb"),
            Act = () => TryYankEmbedded(ent.Owner, limbRef, user, itemRef),
        });
    }
}
