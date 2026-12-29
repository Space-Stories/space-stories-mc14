using Content.Client._Stories.GhostSpectate;
using Content.Shared._Stories.GhostSpectate;
using Content.Shared._Stories.Medical;
using Content.Shared._Stories.Medical.Pain;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Traits.Assorted;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client.UserInterface.Systems.DamageOverlays;

[UsedImplicitly]
public sealed partial class DamageOverlayUiController : UIController
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    [UISystemDependency] private readonly MobThresholdSystem _mobThresholdSystem = default!;
    [UISystemDependency] private readonly GhostSpectateSystem? _ghostSpectate; // Stories-GhostSpectate
    private Overlays.DamageOverlay _overlay = default!;
    private float _overlayAccumulator; // Stories-NewMed

    public override void Initialize()
    {
        _overlay = new Overlays.DamageOverlay();
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttach);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MobThresholdChecked>(OnThresholdCheck);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        ClearOverlay();
        if (args.NewEntity is not { } newEnt || !EntityManager.TryGetComponent<MobStateComponent>(newEnt, out var mobState))
        {
            _overlayManager.RemoveOverlay(_overlay);
            return;
        }

        if (mobState.CurrentState != MobState.Dead)
            UpdateOverlays(newEnt, mobState);

        if (!_overlayManager.HasOverlay<Overlays.DamageOverlay>())
            _overlayManager.AddOverlay(_overlay);
    }
    // Stories-GhostSpectate-End

    private void OnPlayerAttach(LocalPlayerAttachedEvent args)
    {
        ClearOverlay();
        if (!EntityManager.TryGetComponent<MobStateComponent>(args.Entity, out var mobState))
            return;
        if (mobState.CurrentState != MobState.Dead)
            UpdateOverlays(args.Entity, mobState);
        _overlayManager.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        _overlayManager.RemoveOverlay(_overlay);
        ClearOverlay();
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        // Stories-GhostSpectate-Start
        if (args.Target != (_ghostSpectate?.GetViewedEntity(_playerManager.LocalEntity) ?? _playerManager.LocalEntity))
        // Stories-GhostSpectate-End
            return;

        UpdateOverlays(args.Target, args.Component);
    }

    private void OnThresholdCheck(ref MobThresholdChecked args)
    {
        // Stories-GhostSpectate-Start
        if (args.Target != (_ghostSpectate?.GetViewedEntity(_playerManager.LocalEntity) ?? _playerManager.LocalEntity))
        // Stories-GhostSpectate-End
            return;
        UpdateOverlays(args.Target, args.MobState, args.Damageable, args.Threshold);
    }

    private void ClearOverlay()
    {
        _overlay.DeadLevel = 0f;
        _overlay.CritLevel = 0f;
        _overlay.PainLevel = 0f;
        _overlay.OxygenLevel = 0f;
    }

    // Stories-NewMed-Start
    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _overlayAccumulator += args.DeltaSeconds;
        if (_overlayAccumulator < 0.2f)
            return;

        _overlayAccumulator = 0f;

        var viewed = _ghostSpectate?.GetViewedEntity(_playerManager.LocalEntity) ?? _playerManager.LocalEntity;
        if (viewed is not { } entity || !EntityManager.HasComponent<PainComponent>(entity))
            return;

        UpdateOverlays(entity, null);
    }
    // Stories-NewMed-End

    //TODO: Jezi: adjust oxygen and hp overlays to use appropriate systems once bodysim is implemented
    private void UpdateOverlays(EntityUid entity, MobStateComponent? mobState, DamageableComponent? damageable = null, MobThresholdsComponent? thresholds = null)
    {
        if (mobState == null && !EntityManager.TryGetComponent(entity, out mobState) ||
            thresholds == null && !EntityManager.TryGetComponent(entity, out thresholds) ||
            damageable == null && !EntityManager.TryGetComponent(entity, out  damageable))
            return;

        if (!_mobThresholdSystem.TryGetIncapThreshold(entity, out var foundThreshold, thresholds))
            return; //this entity cannot die or crit!!

        if (!thresholds.ShowOverlays)
        {
            ClearOverlay();
            return; //this entity intentionally has no overlays
        }

        var critThreshold = foundThreshold.Value;
        _overlay.State = mobState.CurrentState;

        switch (mobState.CurrentState)
        {
            case MobState.Alive:
            {
                FixedPoint2 painLevel = 0;
                _overlay.PainLevel = 0;
                // Stories-NewMed-Start
                _overlay.OxygenLevel = 0;
                _overlay.CritLevel = 0;

                if (EntityManager.TryGetComponent<PainComponent>(entity, out var pain))
                {
                    var painNumb = !pain.FeelsPain ||
                                   EntityManager.HasComponent<PainNumbnessComponent>(entity) ||
                                   (EntityManager.TryGetComponent<MedicalStatusComponent>(entity, out var med) &&
                                    med.HasChemEffect(ChemEffectFlags.NoPain | ChemEffectFlags.Oxycodone));

                    if (!painNumb)
                    {
                        _overlay.PainLevel = Math.Clamp(pain.Pain / 100f, 0f, 1f);
                        if (_overlay.PainLevel < 0.05f)
                            _overlay.PainLevel = 0;
                    }

                    if (pain.InPainCrit)
                        _overlay.CritLevel = 0.75f;
                }
                else if (!EntityManager.HasComponent<PainNumbnessComponent>(entity))
                // Stories-NewMed-End
                {
                    foreach (var painDamageType in damageable.PainDamageGroups)
                    {
                        damageable.DamagePerGroup.TryGetValue(painDamageType, out var painDamage);
                        painLevel += painDamage;
                    }
                    _overlay.PainLevel = FixedPoint2.Min(1f, painLevel / critThreshold).Float();

                    if (_overlay.PainLevel < 0.05f) // Don't show damage overlay if they're near enough to max.
                    {
                        _overlay.PainLevel = 0;
                    }
                }

                if (damageable.DamagePerGroup.TryGetValue("Airloss", out var oxyDamage))
                {
                    _overlay.OxygenLevel = FixedPoint2.Min(1f, oxyDamage / critThreshold).Float();
                }

                // Stories-NewMed-Start
                if (!EntityManager.TryGetComponent<PainComponent>(entity, out var pain2) || !pain2.InPainCrit)
                    _overlay.CritLevel = 0;
                // Stories-NewMed-End
                _overlay.DeadLevel = 0;
                break;
            }
            case MobState.Critical:
            {
                if (!_mobThresholdSystem.TryGetDeadPercentage(entity,
                        FixedPoint2.Max(0.0, damageable.TotalDamage), out var critLevel))
                    return;
                _overlay.CritLevel = critLevel.Value.Float();

                _overlay.PainLevel = 0;
                _overlay.DeadLevel = 0;
                break;
            }
            case MobState.Dead:
            {
                _overlay.PainLevel = 0;
                _overlay.CritLevel = 0;
                break;
            }
        }
    }
}
