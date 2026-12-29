using Content.Client.Damage;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Wounds;
using Content.Shared.Body.Part;
using Content.Shared.FixedPoint;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._Stories.Medical.Visuals;

public sealed partial class LimbVisualsSystem : EntitySystem
{
    private static readonly ResPath DamRsi = new("_Stories/Mobs/Human/dam_human.rsi");
    private static readonly ResPath RoboticPartsRsi = new("_Stories/Mobs/Human/robotic.rsi");

    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly Dictionary<BodyZone, LimbDamageComponent> _limbMap = new();
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LimbDamageComponent, AfterAutoHandleStateEvent>(OnLimbStateChanged);
        SubscribeLocalEvent<LimbWoundsComponent, AfterAutoHandleStateEvent>(OnLimbStateChanged);
        SubscribeLocalEvent<LimbSurgeryStateComponent, AfterAutoHandleStateEvent>(OnLimbStateChanged);
    }

    private void OnLimbStateChanged<T>(Entity<T> ent, ref AfterAutoHandleStateEvent args) where T : IComponent
    {
        if (!TryComp<BodyPartComponent>(ent.Owner, out var part) || part.Body is not { } bodyUid)
            return;

        if (!TryComp<LocalizedBodyComponent>(bodyUid, out var body) ||
            !TryComp<SpriteComponent>(bodyUid, out var sprite))
        {
            return;
        }

        UpdateMobVisuals((bodyUid, body), (bodyUid, sprite));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < 1.0f)
            return;

        _accumulator = 0f;

        var query = EntityQueryEnumerator<LocalizedBodyComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var body, out var sprite))
        {
            if (HasComp<DamageVisualsComponent>(uid))
                RemCompDeferred<DamageVisualsComponent>(uid);

            UpdateMobVisuals((uid, body), (uid, sprite));
        }
    }

    private void UpdateMobVisuals(Entity<LocalizedBodyComponent> body, Entity<SpriteComponent> sprite)
    {
        _limbBuffer.Clear();
        _limbMap.Clear();
        _localizedBody.GetLimbs(body.AsNullable(), _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            _limbMap[limb.Comp.Zone] = limb.Comp;
        }

        foreach (var limb in _limbBuffer)
        {
            var l = limb.Comp;
            if (GetPartKey(l.Zone) is not { } part)
                continue;

            var severed = (l.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
            var canStump = l.Zone is not (BodyZone.Chest or BodyZone.Groin);
            var parentDestroyed = l.ParentZone is { } pZone &&
                                  _limbMap.TryGetValue(pZone, out var parentLimb) &&
                                  (parentLimb.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;

            SetLayer(
                sprite,
                l.Zone,
                $"st_stump_{part}",
                severed && canStump && (l.Status & LimbStatusFlags.Amputated) == 0 && !parentDestroyed,
                $"stump_{part}_blood",
                Color.FromHex("#B01818"));

            var bruteLevel = severed ? 0 : GetDamageLevel(l.Brute, l.MaxDamage);
            SetLayer(
                sprite,
                l.Zone,
                $"st_brute_{part}",
                !severed && bruteLevel > 0,
                $"grayscale_{part}_{Math.Max(1, bruteLevel)}",
                Color.FromHex("#9E1B1B"));

            var burnLevel = severed ? 0 : GetDamageLevel(l.Burn, l.MaxDamage);
            SetLayer(
                sprite,
                l.Zone,
                $"st_burn_{part}",
                !severed && burnLevel > 0,
                $"burn_{part}_{Math.Max(1, burnLevel)}",
                Color.White);

            var hasBandage = false;
            if (!severed && TryComp<LimbWoundsComponent>(limb, out var wounds) && wounds.Wounds.Count > 0)
            {
                foreach (var w in wounds.Wounds)
                {
                    if (w.Treated && (w.Kind == WoundKind.Cut || w.Kind == WoundKind.Bruise))
                    {
                        hasBandage = true;
                        break;
                    }
                }
            }

            SetLayer(
                sprite,
                l.Zone,
                $"st_bandage_{part}",
                !severed && hasBandage,
                $"grayscale_{part}_1",
                Color.FromHex("#EAEAEA"));

            var splinted = !severed && (l.Status & LimbStatusFlags.Splinted) != 0;
            SetLayer(
                sprite,
                l.Zone,
                $"st_splint_{part}",
                splinted,
                $"bone_{part}",
                Color.FromHex("#C8D8E8"));

            if (GetHumanPartRsiState(l.Zone) is { } partState)
            {
                var isRobo = !severed && (l.Status & LimbStatusFlags.Robot) != 0;
                SetLayerRsi(
                    sprite,
                    l.Zone,
                    $"st_robo_{part}",
                    isRobo,
                    RoboticPartsRsi,
                    partState,
                    Color.White);
            }

            LimbSurgeryStateComponent? surg = null;
            var hasIncision = !severed && TryComp(limb, out surg) && surg.IncisionOpen;
            var wide = hasIncision && surg!.SkinRetracted;
            SetLayer(
                sprite,
                l.Zone,
                $"st_incision_{part}",
                hasIncision,
                wide ? $"incision_wide_{part}" : $"incision_{part}",
                Color.White);
        }
    }

    private void SetLayer(
        Entity<SpriteComponent> sprite,
        BodyZone zone,
        string key,
        bool visible,
        string state,
        Color color)
    {
        SetLayerRsi(sprite, zone, key, visible, DamRsi, state, color);
    }

    private void SetLayerRsi(
        Entity<SpriteComponent> sprite,
        BodyZone zone,
        string key,
        bool visible,
        ResPath rsi,
        string state,
        Color color)
    {
        if (!visible)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var existingIdx, false))
                _sprite.LayerSetVisible(sprite.AsNullable(), existingIdx, false);
            return;
        }

        var idx = EnsureLayerUnderEquipment(sprite, key, zone);
        _sprite.LayerSetSprite(sprite.AsNullable(), idx, new SpriteSpecifier.Rsi(rsi, state));
        _sprite.LayerSetColor(sprite.AsNullable(), idx, color);
        _sprite.LayerSetVisible(sprite.AsNullable(), idx, true);
    }

    private static string? GetHumanPartRsiState(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.LeftArm => "l_arm",
            BodyZone.RightArm => "r_arm",
            BodyZone.LeftHand => "l_hand",
            BodyZone.RightHand => "r_hand",
            BodyZone.LeftLeg => "l_leg",
            BodyZone.RightLeg => "r_leg",
            BodyZone.LeftFoot => "l_foot",
            BodyZone.RightFoot => "r_foot",
            _ => null,
        };
    }

    private int EnsureLayerUnderEquipment(Entity<SpriteComponent> sprite, string key, BodyZone zone)
    {
        if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var existing, false))
            return existing;

        var anchorKey = zone is BodyZone.LeftHand or BodyZone.RightHand or BodyZone.LeftFoot or BodyZone.RightFoot
            ? "gloves"
            : "jumpsuit";

        if (_sprite.LayerMapTryGet(sprite.AsNullable(), anchorKey, out var anchorIdx, false))
        {
            _sprite.AddBlankLayer(sprite, anchorIdx);
            _sprite.LayerMapSet(sprite.AsNullable(), key, anchorIdx);
            return anchorIdx;
        }

        return _sprite.LayerMapReserve(sprite.AsNullable(), key);
    }

    private static int GetDamageLevel(FixedPoint2 dmg, FixedPoint2 max)
    {
        if (dmg <= FixedPoint2.Zero || max <= FixedPoint2.Zero)
            return 0;

        var ratio = dmg.Float() / max.Float();
        if (ratio >= 0.66f)
            return 3;
        if (ratio >= 0.33f)
            return 2;
        return 1;
    }

    private static string? GetPartKey(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Head => "head",
            BodyZone.Chest => "torso",
            BodyZone.Groin => "groin",
            BodyZone.LeftArm => "l_arm",
            BodyZone.RightArm => "r_arm",
            BodyZone.LeftHand => "l_hand",
            BodyZone.RightHand => "r_hand",
            BodyZone.LeftLeg => "l_leg",
            BodyZone.RightLeg => "r_leg",
            BodyZone.LeftFoot => "l_foot",
            BodyZone.RightFoot => "r_foot",
            _ => null,
        };
    }
}
