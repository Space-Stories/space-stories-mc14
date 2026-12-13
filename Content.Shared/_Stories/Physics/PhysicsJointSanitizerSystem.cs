using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics.Joints;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._Stories.Physics;

public sealed class PhysicsJointSanitizerSystem : EntitySystem
{
    [Dependency] private readonly SharedJointSystem _joints = default!;

    private EntityQuery<JointComponent> _jointQuery;
    private EntityQuery<JointRelayTargetComponent> _relayTargetQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<TransformComponent> _xformQuery;

    private readonly HashSet<Joint> _jointsToRemove = new();
    private readonly List<(EntityUid Uid, JointComponent Comp)> _relaysToClear = new();
    private readonly List<EntityUid> _staleRelayed = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(SharedJointSystem));
        UpdatesBefore.Add(typeof(SharedPhysicsSystem));

        _jointQuery = GetEntityQuery<JointComponent>();
        _relayTargetQuery = GetEntityQuery<JointRelayTargetComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var jointQuery = EntityQueryEnumerator<JointComponent>();
        while (jointQuery.MoveNext(out var uid, out var jointComp))
        {
            if (jointComp.Relay is { } relay)
            {
                if (TerminatingOrDeleted(relay) ||
                    !_physicsQuery.HasComp(relay) ||
                    !_xformQuery.TryComp(relay, out var relayXform) ||
                    relayXform.MapID == MapId.Nullspace)
                {
                    _relaysToClear.Add((uid, jointComp));
                }
                else if (!_relayTargetQuery.TryComp(relay, out var relayTarget) || !relayTarget.Relayed.Contains(uid))
                {
                    relayTarget = EnsureComp<JointRelayTargetComponent>(relay);
                    if (relayTarget.Relayed.Add(uid))
                        Dirty(relay, relayTarget);
                }
            }

            foreach (var joint in jointComp.GetJoints.Values)
            {
                var uidA = joint.BodyAUid;
                var uidB = joint.BodyBUid;

                if (_jointQuery.TryComp(uidA, out var compA) && compA.Relay is { } relayA)
                    uidA = relayA;

                if (_jointQuery.TryComp(uidB, out var compB) && compB.Relay is { } relayB)
                    uidB = relayB;

                if (uidA == uidB ||
                    TerminatingOrDeleted(uidA) ||
                    TerminatingOrDeleted(uidB) ||
                    !_physicsQuery.TryComp(uidA, out var bodyA) ||
                    !_physicsQuery.TryComp(uidB, out var bodyB) ||
                    !_xformQuery.TryComp(uidA, out var xformA) ||
                    !_xformQuery.TryComp(uidB, out var xformB) ||
                    xformA.MapID == MapId.Nullspace ||
                    xformA.MapID != xformB.MapID ||
                    bodyA.Island ||
                    bodyA.IslandIndex.Count > 0 ||
                    bodyB.Island ||
                    bodyB.IslandIndex.Count > 0)
                {
                    _jointsToRemove.Add(joint);
                }
            }
        }

        foreach (var (uid, comp) in _relaysToClear)
        {
            _joints.SetRelay(uid, null, comp);
        }
        _relaysToClear.Clear();

        foreach (var joint in _jointsToRemove)
        {
            _joints.RemoveJoint(joint);
        }
        _jointsToRemove.Clear();

        var relayQuery = EntityQueryEnumerator<JointRelayTargetComponent>();
        while (relayQuery.MoveNext(out var uid, out var relayTarget))
        {
            _staleRelayed.Clear();
            foreach (var relayed in relayTarget.Relayed)
            {
                if (TerminatingOrDeleted(relayed) ||
                    !_jointQuery.TryComp(relayed, out var relayedJoint) ||
                    relayedJoint.Relay != uid)
                {
                    _staleRelayed.Add(relayed);
                }
            }

            if (_staleRelayed.Count > 0)
            {
                foreach (var relayed in _staleRelayed)
                {
                    relayTarget.Relayed.Remove(relayed);
                }

                Dirty(uid, relayTarget);
            }
        }
    }
}
