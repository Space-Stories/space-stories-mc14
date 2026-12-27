using Content.Shared._RMC14.Synth;
using Content.Shared.ActionBlocker;
using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Synth;

public sealed class StoriesSynthGripSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly TimeSpan BreakoutDuration = TimeSpan.FromSeconds(1.5);

    public override void Initialize()
    {
        SubscribeLocalEvent<SynthComponent, PullStartedMessage>(OnSynthPullStarted);
        SubscribeLocalEvent<SynthComponent, PullStoppedMessage>(OnSynthPullStopped);

        SubscribeLocalEvent<STSynthGrippedComponent, ComponentStartup>(OnGrippedStartup);
        SubscribeLocalEvent<STSynthGrippedComponent, ComponentRemove>(OnGrippedRemove);
        SubscribeLocalEvent<STSynthGrippedComponent, UpdateCanMoveEvent>(OnGrippedCanMove);
        SubscribeLocalEvent<STSynthGrippedComponent, StopBeingPulledAlertEvent>(OnGrippedStopBeingPulledAlert, before: [typeof(PullingSystem)]);
        SubscribeLocalEvent<STSynthGrippedComponent, MoveInputEvent>(OnGrippedMoveInput);
        SubscribeLocalEvent<STSynthGrippedComponent, STSynthGripBreakoutDoAfterEvent>(OnGrippedBreakoutDoAfter);
        SubscribeLocalEvent<STSynthGrippedComponent, BuckleAttemptEvent>(OnGrippedBuckleAttempt);
        SubscribeLocalEvent<STSynthGrippedComponent, IsEquippingAttemptEvent>(OnGrippedEquipAttempt);
        SubscribeLocalEvent<STSynthGrippedComponent, IsUnequippingAttemptEvent>(OnGrippedUnequipAttempt);
    }

    private void OnSynthPullStarted(Entity<SynthComponent> ent, ref PullStartedMessage args)
    {
        if (ent.Owner != args.PullerUid || _timing.ApplyingState)
            return;

        EnsureComp<STSynthGrippedComponent>(args.PulledUid);
    }

    private void OnSynthPullStopped(Entity<SynthComponent> ent, ref PullStoppedMessage args)
    {
        if (ent.Owner != args.PullerUid || _timing.ApplyingState)
            return;

        RemComp<STSynthGrippedComponent>(args.PulledUid);
    }

    private void OnGrippedStartup(Entity<STSynthGrippedComponent> ent, ref ComponentStartup args)
    {
        _actionBlocker.UpdateCanMove(ent);
    }

    private void OnGrippedRemove(Entity<STSynthGrippedComponent> ent, ref ComponentRemove args)
    {
        _actionBlocker.UpdateCanMove(ent);
    }

    private void OnGrippedCanMove(Entity<STSynthGrippedComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!TryComp(ent, out PullableComponent? pullable) || pullable.Puller == null)
            return;

        args.Cancel();
    }

    private void OnGrippedStopBeingPulledAlert(Entity<STSynthGrippedComponent> ent, ref StopBeingPulledAlertEvent args)
    {
        if (!IsGripped(ent))
            return;

        StartBreakoutDoAfter(ent);
        args.Handled = true;
    }

    private void OnGrippedMoveInput(Entity<STSynthGrippedComponent> ent, ref MoveInputEvent args)
    {
        if (!args.HasDirectionalMovement || !IsGripped(ent))
            return;

        StartBreakoutDoAfter(ent);
    }

    private void StartBreakoutDoAfter(Entity<STSynthGrippedComponent> ent)
    {
        var ev = new STSynthGripBreakoutDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, ent, BreakoutDuration, ev, ent)
        {
            BreakOnMove = false,
            BreakOnDamage = false,
            NeedHand = false,
            CancelDuplicate = false,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnGrippedBreakoutDoAfter(Entity<STSynthGrippedComponent> ent, ref STSynthGripBreakoutDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (!TryComp(ent, out PullableComponent? pullable) || pullable.Puller == null)
            return;

        _pulling.TryStopPull(ent, pullable);
        args.Handled = true;
    }

    private void OnGrippedBuckleAttempt(Entity<STSynthGrippedComponent> ent, ref BuckleAttemptEvent args)
    {
        if (!TryComp(ent, out PullableComponent? pullable) || pullable.Puller == null)
            return;

        if (args.User == pullable.Puller)
            return;

        args.Cancelled = true;
    }

    private bool IsGripped(Entity<STSynthGrippedComponent> ent)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return false;

        return TryComp(ent, out PullableComponent? pullable) && pullable.Puller != null;
    }

    private void OnGrippedEquipAttempt(Entity<STSynthGrippedComponent> ent, ref IsEquippingAttemptEvent args)
    {
        if (args.Equipee == ent.Owner && IsGripped(ent))
            args.Cancel();
    }

    private void OnGrippedUnequipAttempt(Entity<STSynthGrippedComponent> ent, ref IsUnequippingAttemptEvent args)
    {
        if (args.Unequipee == ent.Owner && IsGripped(ent))
            args.Cancel();
    }
}
