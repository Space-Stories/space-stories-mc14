using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Physics;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Serialization;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

public sealed partial class XenoGorillaGrabEvent : EntityTargetActionEvent;
public sealed partial class XenoGorillaRockPullEvent : InstantActionEvent;

[ByRefEvent]
public readonly record struct XenoGorillaThrowImpactEvent(EntityUid Thrown, EntityUid Owner);
[Serializable, NetSerializable]
public sealed partial class XenoGorillaDropHeldEvent : EntityEventArgs;

[RegisterComponent, NetworkedComponent]
public sealed partial class XenoGorillaThrowableComponent : Component
{
    [DataField] public DamageSpecifier MarineDamage = new();
    [DataField] public DamageSpecifier StructureDamage = new();
    [DataField] public DamageSpecifier RageStructureDamage = new();
    [DataField] public DamageSpecifier WallDamage = new();
    [DataField] public DamageSpecifier SelfDamage = new();
    [DataField] public DamageSpecifier LandSelfDamage = new();
    [DataField] public bool DestroyOnHit;
    [DataField] public bool DestroyOnLand;
    [DataField] public bool PlayImpactSound;
    [DataField] public float HeldSpeedMultiplier = 0.8f;
    [DataField] public float RageHeldSpeedMultiplier = 0.8f;
    [DataField] public TimeSpan MarineSlowDuration = TimeSpan.FromSeconds(3);
    [DataField] public float MarineSlowMultiplier = 0.7f;
    [DataField] public TimeSpan? ThrowCooldown;
    [DataField] public float KnockbackDistance = 0.75f;
    [DataField] public float? MassOverride;
    [DataField] public EntProtoId? DestroyEffect;
}

[DataRecord]
public sealed partial class XenoGorillaThrowableData
{
    [DataField] public DamageSpecifier MarineDamage = new() { DamageDict = { ["Blunt"] = 30 } };
    [DataField] public DamageSpecifier StructureDamage = new() { DamageDict = { ["Blunt"] = 25 } };
    [DataField] public DamageSpecifier RageStructureDamage = new() { DamageDict = { ["Blunt"] = 38 } };
    [DataField] public DamageSpecifier SelfDamage = new();
    [DataField] public DamageSpecifier LandSelfDamage = new();
    [DataField] public DamageSpecifier ImpactSelfDamage = new() { DamageDict = { ["Blunt"] = 100 } };
    [DataField] public bool DestroyOnHit = true;
    [DataField] public bool PlayImpactSound;
    [DataField] public float HeldSpeedMultiplier = 0.8f;
    [DataField] public float RageHeldSpeedMultiplier = 0.8f;
    [DataField] public TimeSpan MarineSlowDuration = TimeSpan.FromSeconds(3);
    [DataField] public float MarineSlowMultiplier = 0.7f;
    [DataField] public float KnockbackDistance = 0.75f;
    [DataField] public TimeSpan ThrowCooldown = TimeSpan.FromSeconds(1);
}

[Serializable, NetSerializable]
public sealed partial class XenoGorillaThrowDoAfter : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class XenoGorillaRockPullDoAfter : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class XenoGorillaBreakFreeDoAfter : SimpleDoAfterEvent;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class XenoGorillaHeldComponent : Component
{
    [DataField, AutoNetworkedField] public EntityUid Held;
    [DataField, AutoNetworkedField] public bool IsMarine;
    [DataField, AutoNetworkedField] public bool IsSmallDrone;
    [DataField, AutoNetworkedField] public bool IsBoulder;
    [DataField, AutoNetworkedField] public bool InHand;
    [DataField, AutoNetworkedField] public float HeldMultiplier = 0.8f;
    [DataField] public TimeSpan EscapeAt;
}

[RegisterComponent]
public sealed partial class XenoGorillaGrabImmuneComponent : Component
{
    public TimeSpan ExpiresAt;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenoGorillaHeldItemComponent : Component
{
    [DataField, AutoNetworkedField] public EntityUid Holder;
    [DataField, AutoNetworkedField] public BodyType OriginalBodyType;
    [DataField, AutoNetworkedField] public bool OriginalCanCollide = true;
    [DataField, AutoNetworkedField] public bool PhysicsModified;
    [DataField, AutoNetworkedField] public bool InHand;
    [DataField, AutoNetworkedField] public bool TempItem;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenoGorillaThrownComponent : Component
{
    [DataField, AutoNetworkedField] public EntityUid GorillaOwner;
    [DataField, AutoNetworkedField] public bool IsMarine;
    [DataField, AutoNetworkedField] public bool IsSmallDrone;
    [DataField, AutoNetworkedField] public bool Hit;
    public bool LandProcessed;
}
