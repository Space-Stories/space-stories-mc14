using System.Numerics;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.FixedPoint;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Utility;

namespace Content.Client._Stories.Medical.Targeting;

public sealed class TargetingDollControl : UIWidget
{
    private const float DollSize = 96f;

    private static readonly ResPath BaseRsi = new("_Stories/Interface/zone_sel_base.rsi");
    private static readonly ResPath ZoneRsi = new("_Stories/Interface/zone_sel.rsi");

    private static readonly (BodyZone Zone, string State)[] ZoneStates =
    {
        (BodyZone.Chest, "chest"),
        (BodyZone.Groin, "groin"),
        (BodyZone.Head, "head"),
        (BodyZone.Eyes, "eyes"),
        (BodyZone.Mouth, "mouth"),
        (BodyZone.LeftArm, "l_arm"),
        (BodyZone.RightArm, "r_arm"),
        (BodyZone.LeftHand, "l_hand"),
        (BodyZone.RightHand, "r_hand"),
        (BodyZone.LeftLeg, "l_leg"),
        (BodyZone.RightLeg, "r_leg"),
        (BodyZone.LeftFoot, "l_foot"),
        (BodyZone.RightFoot, "r_foot"),
    };

    private readonly TextureRect _baseRect;
    private readonly Dictionary<BodyZone, TextureRect> _zoneRects = new();
    private readonly Dictionary<BodyZone, LimbDamageComponent> _lastLimbs = new();
    private BodyZone _selectedZone = BodyZone.Chest;
    private BodyZone? _hoveredZone;
    private bool _texturesLoaded;

    public event Action<BodyZone>? OnZoneSelected;

    public TargetingDollControl()
    {
        Visible = false;

        var dollContainer = new LayoutContainer
        {
            MinSize = new Vector2(DollSize, DollSize),
            MaxSize = new Vector2(DollSize, DollSize),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
        AddChild(dollContainer);

        _baseRect = new TextureRect
        {
            Stretch = TextureRect.StretchMode.Scale,
            SetSize = new Vector2(DollSize, DollSize),
        };
        dollContainer.AddChild(_baseRect);

        foreach (var (zone, _) in ZoneStates)
        {
            var rect = new TextureRect
            {
                Stretch = TextureRect.StretchMode.Scale,
                SetSize = new Vector2(DollSize, DollSize),
            };
            dollContainer.AddChild(rect);
            _zoneRects[zone] = rect;
        }

        var clickOverlay = new DollHitControl
        {
            MouseFilter = MouseFilterMode.Stop,
            SetSize = new Vector2(DollSize, DollSize),
        };
        clickOverlay.OnKeyBindDown += OnDollKeyBindDown;
        clickOverlay.OnHoverMoved += OnDollMouseMoved;
        clickOverlay.OnHoverExited += OnDollMouseExited;
        dollContainer.AddChild(clickOverlay);
    }

    private sealed class DollHitControl : Control
    {
        public event Action<GUIMouseMoveEventArgs>? OnHoverMoved;
        public event Action? OnHoverExited;

        protected override void MouseMove(GUIMouseMoveEventArgs args)
        {
            base.MouseMove(args);
            OnHoverMoved?.Invoke(args);
        }

        protected override void MouseExited()
        {
            base.MouseExited();
            OnHoverExited?.Invoke();
        }
    }

    public void EnsureTextures(SpriteSystem sprite)
    {
        if (_texturesLoaded)
            return;

        _texturesLoaded = true;
        _baseRect.Texture = sprite.Frame0(new SpriteSpecifier.Rsi(BaseRsi, "zone_sel"));

        foreach (var (zone, state) in ZoneStates)
        {
            _zoneRects[zone].Texture = sprite.Frame0(new SpriteSpecifier.Rsi(ZoneRsi, state));
        }
    }

    private void OnDollMouseMoved(GUIMouseMoveEventArgs args)
    {
        var hovered = HitTest(args.RelativePosition);
        if (_hoveredZone == hovered)
            return;

        _hoveredZone = hovered;
        RefreshVisuals();
    }

    private void OnDollMouseExited()
    {
        if (_hoveredZone == null)
            return;

        _hoveredZone = null;
        RefreshVisuals();
    }

    private void OnDollKeyBindDown(GUIBoundKeyEventArgs args)
    {
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        var zone = HitTest(args.RelativePosition);
        _selectedZone = zone;
        RefreshVisuals();
        OnZoneSelected?.Invoke(zone);
        args.Handle();
    }

    private static BodyZone HitTest(Vector2 relPos)
    {
        var px = Math.Clamp((int)(relPos.X / DollSize * 32f), 0, 31);
        var py = Math.Clamp((int)(relPos.Y / DollSize * 32f), 0, 31);
        return HitTestZone(px, py);
    }

    private static BodyZone HitTestZone(int px, int py)
    {
        if (py < 10)
        {
            if (px is >= 13 and <= 18)
            {
                if (py is 4 or 5)
                    return BodyZone.Eyes;
                if (py is 7 or 8)
                    return BodyZone.Mouth;
            }

            return BodyZone.Head;
        }

        if (py <= 17)
        {
            if (px < 12)
                return BodyZone.RightArm;
            if (px > 19)
                return BodyZone.LeftArm;
            return BodyZone.Chest;
        }

        if (py <= 20)
        {
            if (px < 12)
                return BodyZone.RightHand;
            if (px > 19)
                return BodyZone.LeftHand;
            return BodyZone.Groin;
        }

        if (py <= 27)
            return px < 16 ? BodyZone.RightLeg : BodyZone.LeftLeg;

        return px < 16 ? BodyZone.RightFoot : BodyZone.LeftFoot;
    }

    public void SetSelectedZone(BodyZone zone)
    {
        _selectedZone = zone;
        RefreshVisuals();
    }

    public void UpdateState(BodyZone selected, IReadOnlyDictionary<BodyZone, LimbDamageComponent> limbs)
    {
        _selectedZone = selected;
        _lastLimbs.Clear();
        foreach (var (k, v) in limbs)
        {
            _lastLimbs[k] = v;
        }

        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        foreach (var (zone, rect) in _zoneRects)
        {
            if (_hoveredZone == zone)
            {
                rect.ModulateSelfOverride = Color.FromHex("#5CE1E6").WithAlpha(1.0f);
                continue;
            }

            if (zone == _selectedZone)
            {
                rect.ModulateSelfOverride = Color.FromHex("#E03030").WithAlpha(0.95f);
                continue;
            }

            var physical = BodyZoneHelper.ToPhysicalZone(zone);
            var tint = Color.Transparent;

            if (_lastLimbs.TryGetValue(physical, out var limb))
            {
                if ((limb.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0)
                    tint = Color.FromHex("#2E2E2E").WithAlpha(0.75f);
                else if ((limb.Status & LimbStatusFlags.Broken) != 0)
                    tint = Color.FromHex("#A82828").WithAlpha(0.45f);
                else if (limb.Brute + limb.Burn > FixedPoint2.Zero)
                    tint = Color.FromHex("#C27A20").WithAlpha(0.40f);
            }

            rect.ModulateSelfOverride = tint;
        }
    }
}
