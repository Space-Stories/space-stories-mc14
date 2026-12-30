using Content.Shared.Weapons.Melee.Components;

namespace Content.Shared.Weapons.Melee.Events;

[ByRefEvent]
public record struct BeforeMeleeAttackEvent(
    EntityUid User,
    EntityUid WeaponUid,
    MeleeWeaponComponent Weapon,
    AttackEvent Attack,
    bool Handled = false);
