using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Dismemberment;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._Stories.Medical.Visuals;

public sealed partial class SeveredLimbVisualsSystem : EntitySystem
{
    private static readonly ResPath HumanPartsRsi = new("Mobs/Species/Human/parts.rsi");
    private static readonly ResPath RoboticPartsRsi = new("_Stories/Mobs/Human/robotic.rsi");
    private static readonly ResPath DamRsi = new("_Stories/Mobs/Human/dam_human.rsi");
    private static readonly ResPath EyesRsi = new("Mobs/Customization/eyes.rsi");

    [Dependency] private MarkingManager _markings = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SeveredLimbVisualsComponent, ComponentStartup>(OnVisualsChanged);
        SubscribeLocalEvent<SeveredLimbVisualsComponent, AfterAutoHandleStateEvent>(OnVisualsStateChanged);
    }

    private void OnVisualsChanged(Entity<SeveredLimbVisualsComponent> ent, ref ComponentStartup args)
    {
        ApplyVisuals(ent);
    }

    private void OnVisualsStateChanged(Entity<SeveredLimbVisualsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ApplyVisuals(ent);
    }

    private void ApplyVisuals(Entity<SeveredLimbVisualsComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return;

        var comp = ent.Comp;
        var partsRsi = comp.IsRobot ? RoboticPartsRsi : HumanPartsRsi;
        var limbColor = comp.IsRobot ? Color.White : comp.SkinColor;

        if (_sprite.LayerExists((ent.Owner, sprite), 0))
        {
            if (comp.IsRobot && GetPartKey(comp.Zone) is { } baseState)
                _sprite.LayerSetSprite((ent.Owner, sprite), 0, new SpriteSpecifier.Rsi(RoboticPartsRsi, baseState));

            _sprite.LayerSetColor((ent.Owner, sprite), 0, limbColor);
        }

        if (comp.HasChildExtremity)
        {
            var childState = comp.Zone switch
            {
                BodyZone.LeftArm => "l_hand",
                BodyZone.RightArm => "r_hand",
                BodyZone.LeftLeg => "l_foot",
                BodyZone.RightLeg => "r_foot",
                _ => null,
            };

            if (childState != null)
            {
                var idx = _sprite.LayerMapReserve((ent.Owner, sprite), "st_child");
                _sprite.LayerSetSprite((ent.Owner, sprite), idx, new SpriteSpecifier.Rsi(partsRsi, childState));
                _sprite.LayerSetColor((ent.Owner, sprite), idx, limbColor);
                _sprite.LayerSetVisible((ent.Owner, sprite), idx, true);
            }
        }
        else if (_sprite.LayerMapTryGet((ent.Owner, sprite), "st_child", out var existingChild, false))
        {
            _sprite.LayerSetVisible((ent.Owner, sprite), existingChild, false);
        }

        ApplyDamageOverlay((ent.Owner, sprite), "st_brute", comp.Zone, comp.BruteLevel, isBurn: false);
        ApplyDamageOverlay((ent.Owner, sprite), "st_burn", comp.Zone, comp.BurnLevel, isBurn: true);

        if (comp.Zone != BodyZone.Head)
            return;

        var eyeIdx = _sprite.LayerMapReserve((ent.Owner, sprite), "st_eyes");
        _sprite.LayerSetSprite((ent.Owner, sprite), eyeIdx, new SpriteSpecifier.Rsi(EyesRsi, "eyes"));
        _sprite.LayerSetColor((ent.Owner, sprite), eyeIdx, comp.EyeColor);
        _sprite.LayerSetVisible((ent.Owner, sprite), eyeIdx, true);

        ApplyMarkingLayer((ent.Owner, sprite), "st_facial_hair", comp.FacialHairStyleId, comp.FacialHairColor);
        ApplyMarkingLayer((ent.Owner, sprite), "st_hair", comp.HairStyleId, comp.HairColor);
    }

    private void ApplyDamageOverlay(Entity<SpriteComponent> sprite, string key, BodyZone zone, byte level, bool isBurn)
    {
        if (level == 0 || GetPartKey(zone) is not { } partKey)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var existing, false))
                _sprite.LayerSetVisible(sprite.AsNullable(), existing, false);
            return;
        }

        var state = isBurn ? $"burn_{partKey}_{level}" : $"grayscale_{partKey}_{level}";
        var color = isBurn ? Color.White : Color.FromHex("#9E1B1B");
        var idx = _sprite.LayerMapReserve(sprite.AsNullable(), key);
        _sprite.LayerSetSprite(sprite.AsNullable(), idx, new SpriteSpecifier.Rsi(DamRsi, state));
        _sprite.LayerSetColor(sprite.AsNullable(), idx, color);
        _sprite.LayerSetVisible(sprite.AsNullable(), idx, true);
    }

    private static string? GetPartKey(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Head => "head",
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

    private void ApplyMarkingLayer(Entity<SpriteComponent> sprite, string key, string? styleId, Color color)
    {
        if (string.IsNullOrEmpty(styleId) ||
            !_markings.TryGetMarking(new Marking(styleId, new[] { color }), out var proto) ||
            proto.Sprites.Count == 0)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var existing, false))
                _sprite.LayerSetVisible(sprite.AsNullable(), existing, false);
            return;
        }

        var idx = _sprite.LayerMapReserve(sprite.AsNullable(), key);
        _sprite.LayerSetSprite(sprite.AsNullable(), idx, proto.Sprites[0]);
        _sprite.LayerSetColor(sprite.AsNullable(), idx, color);
        _sprite.LayerSetVisible(sprite.AsNullable(), idx, true);
    }
}
