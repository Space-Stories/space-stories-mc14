using System.Diagnostics.CodeAnalysis;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._Stories.Medical.Wounds;

public sealed partial class WoundTreatmentSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private LimbWoundsSystem _limbWounds = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SkillsSystem _skills = default!;
    [Dependency] private SharedStackSystem _stacks = default!;
    [Dependency] private StoriesSurgerySystem _surgery = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WoundTreaterComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<WoundTreaterComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<WoundTreaterComponent, TreatWoundDoAfterEvent>(OnDoAfter);
    }

    private void OnUseInHand(Entity<WoundTreaterComponent> ent, ref UseInHandEvent args)
    {
        StartTreatment(args.User, args.User, ent, out var handled);
        args.Handled = handled;
    }

    private void OnAfterInteract(Entity<WoundTreaterComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Target == null)
            return;

        StartTreatment(args.User, args.Target.Value, ent, out var handled);
        args.Handled = handled;
    }

    private void StartTreatment(EntityUid user, EntityUid target, Entity<WoundTreaterComponent> treater, out bool handled)
    {
        handled = false;

        if (_surgery.TryStartItemSurgery(user, target, treater.Owner))
        {
            handled = true;
            return;
        }

        if (!CanTreatPopup(user, target, treater, out var limb, out _, out handled))
            return;

        handled = true;

        var delay = TimeSpan.Zero;
        if (!HasRequiredSkills(user, treater))
        {
            var skillDelay = _skills.GetDelay(user, treater.Owner);
            delay = skillDelay > TimeSpan.Zero ? skillDelay : TimeSpan.FromSeconds(1);
        }

        if (treater.Comp.IsSuture)
        {
            var skillLevel = _skills.GetSkill(user, treater.Comp.DoAfterSkill);
            var mults = treater.Comp.DoAfterSkillMultipliers;
            var mult = skillLevel >= 0 && skillLevel < mults.Length ? mults[skillLevel] : 1f;
            var suturable = _limbWounds.GetAvailableSutureAmount(limb, treater.Comp.Wound);
            var baseSeconds = Math.Max(0.5f, 0.25f * suturable.Float());
            delay = TimeSpan.FromSeconds(baseSeconds) * mult;
        }
        else if (treater.Comp.ScalingDoAfter > TimeSpan.Zero)
        {
            var skillLevel = _skills.GetSkill(user, treater.Comp.DoAfterSkill);
            var mults = treater.Comp.DoAfterSkillMultipliers;
            var mult = skillLevel >= 0 && skillLevel < mults.Length ? mults[skillLevel] : 1f;
            delay = treater.Comp.ScalingDoAfter * mult;
        }

        if (user == target)
            delay *= treater.Comp.SelfTargetDoAfterMultiplier;

        if (delay > TimeSpan.Zero)
            _audio.PlayPredicted(treater.Comp.TreatBeginSound, user, user);

        var ev = new TreatWoundDoAfterEvent();
        var args = new DoAfterArgs(EntityManager, user, delay, ev, treater, target, treater)
        {
            BreakOnMove = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
            TargetEffect = "RMCEffectHealBusy",
        };

        if (_doAfter.TryStartDoAfter(args, out var id))
        {
            treater.Comp.CurrentDoAfter = id.Value.Index;
            Dirty(treater);
        }
    }

    private void OnDoAfter(Entity<WoundTreaterComponent> treater, ref TreatWoundDoAfterEvent args)
    {
        treater.Comp.CurrentDoAfter = null;
        Dirty(treater);

        var user = args.User;
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (!CanTreatPopup(user, target, treater, out var limb, out var healAmount, out var handled))
        {
            args.Handled = handled;
            return;
        }

        args.Handled = true;
        if (!_net.IsServer)
            return;

        var treated = false;

        if (treater.Comp.IsSuture || !treater.Comp.Consumable)
        {
            treated = _limbWounds.ApplySutures(target, limb, treater.Comp.Wound);
        }
        else
        {
            if (treater.Comp.Wound == WoundType.Brute)
            {
                if (treater.Comp.Treats)
                {
                    if (TryComp<LimbBleedingComponent>(limb, out var limbBleed) && limbBleed.ExternalLoss > 0f)
                    {
                        _bleeding.StopExternalBleeding(limb);
                        treated = true;
                    }

                    if (_limbWounds.BandageLimb(limb))
                        treated = true;
                }
            }
            else if (treater.Comp.Wound == WoundType.Burn)
            {
                if (treater.Comp.Treats && _limbWounds.SalveLimb(limb, treater.Comp.ClearsThirdDegreeBurns))
                    treated = true;
            }

            if (healAmount < FixedPoint2.Zero && TryComp(target, out DamageableComponent? damageable))
            {
                var actualHeal = healAmount;
                if (HasComp<LimbSuturesComponent>(limb))
                {
                    var suturePortion = -healAmount * 0.5f;
                    _limbWounds.AddKitSutures(limb, treater.Comp.Wound, suturePortion);
                    actualHeal = healAmount * 0.5f;
                }

                var spec = new DamageSpecifier();
                var defaultType = treater.Comp.Wound == WoundType.Brute ? "Blunt" : "Heat";
                spec.DamageDict[defaultType] = actualHeal;
                var ctx = new LocalizedDamageContext(limb.Comp.Zone, DamageDistribution.Single);
                _damageable.TryChangeDamage(target, spec, true, damageable: damageable, origin: user, tool: treater, localized: ctx);
                treated = true;
            }
        }

        if (!treated)
        {
            if (user == target && treater.Comp.NoWoundsOnUserPopup is { } selfPopup)
                _popup.PopupEntity(Loc.GetString(selfPopup), user, user);
            else if (user != target && treater.Comp.NoWoundsOnTargetPopup is { } otherPopup)
                _popup.PopupEntity(Loc.GetString(otherPopup), user, user);
            return;
        }

        _audio.PlayPvs(treater.Comp.TreatEndSound, target);

        if (treater.Comp.Consumable)
        {
            if (TryComp(treater, out StackComponent? stack))
                _stacks.Use(treater, treater.Comp.StackCost, stack);
            else
                QueueDel(treater);
        }
        else if (CanTreatPopup(user, target, treater, out _, out _, out _, false))
        {
            args.Repeat = true;
        }

        var userPopup = treater.Comp.UserPopup;
        var targetPopup = treater.Comp.TargetPopup;
        var othersPopup = treater.Comp.OthersPopup;

        if (userPopup != null)
            _popup.PopupEntity(Loc.GetString(userPopup, ("target", target)), target, user);
        if (user != target && targetPopup != null)
            _popup.PopupEntity(Loc.GetString(targetPopup, ("user", user)), target, target, PopupType.Large);
        if (user != target && othersPopup != null)
        {
            var others = Filter.PvsExcept(target).RemoveWhereAttachedEntity(e => e == user || e == target);
            _popup.PopupEntity(Loc.GetString(othersPopup, ("user", user), ("target", target)), user, others, true);
        }
    }

    private bool CanTreatPopup(
        EntityUid user,
        EntityUid target,
        Entity<WoundTreaterComponent> treater,
        [NotNullWhen(true)] out Entity<LimbDamageComponent> targetLimb,
        out FixedPoint2 healDamage,
        out bool handled,
        bool doPopups = true)
    {
        targetLimb = default;
        healDamage = FixedPoint2.Zero;
        handled = false;

        if (!TryComp(target, out LocalizedBodyComponent? locBody))
            return false;

        handled = true;

        var hasSkill = HasRequiredSkills(user, treater);
        if (!hasSkill && !treater.Comp.CanUseUnskilled)
        {
            if (doPopups)
                _popup.PopupClient(Loc.GetString("rmc-skills-cant-use", ("item", treater.Owner)), user, user, PopupType.SmallCaution);
            return false;
        }

        healDamage = (hasSkill ? treater.Comp.Damage : treater.Comp.UnskilledDamage ?? treater.Comp.Damage) ?? FixedPoint2.Zero;

        if (!TryPickLimbToTreat(user, (target, locBody), treater, out targetLimb))
        {
            if (doPopups)
            {
                if (user == target && treater.Comp.NoneSelfPopup is { } selfPopup)
                    _popup.PopupClient(Loc.GetString(selfPopup), user, user);
                else if (user != target && treater.Comp.NoneOtherPopup is { } otherPopup)
                    _popup.PopupClient(Loc.GetString(otherPopup, ("target", target)), user, user);
            }

            return false;
        }

        return true;
    }

    private bool TryPickLimbToTreat(
        EntityUid user,
        Entity<LocalizedBodyComponent> body,
        Entity<WoundTreaterComponent> treater,
        out Entity<LimbDamageComponent> picked)
    {
        picked = default;
        var zone = TryComp<StoriesTargetingComponent>(user, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(body.AsNullable(), zone, out var limb))
            return false;

        if ((limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0)
            return false;

        if (TryComp<LimbSurgeryStateComponent>(limb, out var surg) && surg.IncisionOpen)
            return false;

        var score = FixedPoint2.Zero;
        if (treater.Comp.IsSuture || !treater.Comp.Consumable)
        {
            score = _limbWounds.GetAvailableSutureAmount(limb, treater.Comp.Wound);
        }
        else if (treater.Comp.Wound == WoundType.Brute)
        {
            var hasWounds = TryComp<LimbWoundsComponent>(limb, out var bruteWounds) && bruteWounds.Wounds.Count > 0;
            if (_limbWounds.HasUntreatedOnLimb(limb, WoundType.Brute) ||
                (TryComp<LimbBleedingComponent>(limb, out var bleed) && bleed.ExternalLoss > 0f) ||
                (!hasWounds && limb.Comp.Brute > FixedPoint2.Zero))
            {
                score = limb.Comp.Brute + FixedPoint2.New(1);
            }
        }
        else if (treater.Comp.Wound == WoundType.Burn)
        {
            var hasWounds = TryComp<LimbWoundsComponent>(limb, out var burnWounds) && burnWounds.Wounds.Count > 0;
            if (_limbWounds.HasUntreatedOnLimb(limb, WoundType.Burn) ||
                (treater.Comp.ClearsThirdDegreeBurns && (limb.Comp.Status & LimbStatusFlags.ThirdDegreeBurns) != 0) ||
                (!hasWounds && limb.Comp.Burn > FixedPoint2.Zero))
            {
                score = limb.Comp.Burn + FixedPoint2.New(1);
            }
        }

        if (score <= FixedPoint2.Zero)
            return false;

        picked = limb;
        return true;
    }

    private bool HasRequiredSkills(EntityUid user, Entity<WoundTreaterComponent> treater)
    {
        foreach (var (skill, level) in treater.Comp.Skills)
        {
            if (!_skills.HasSkill(user, skill, level))
                return false;
        }

        return true;
    }
}
