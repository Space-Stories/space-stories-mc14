using Content.Client.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private static readonly Dictionary<EntProtoId, RSI.StateId> HunterBatteryGunStates = new()
    {
        ["STWeaponPlasmaCarbine"] = "plasma-carbine",
        ["STWeaponPlasmaPistol"] = "plasma-pistol",
        ["STWeaponPlasmaRifle"] = "plasma-rifle",
        ["STWeaponSpikeLauncher"] = "spike-launcher",
    };

    private static readonly RSI.StateId EmptyHunterBatteryGunState = "empty";

    private void UpdateHunterBatteryVisuals(EntityUid uid)
    {
        if (MetaData(uid).EntityPrototype is not { } prototype
            || !HunterBatteryGunStates.TryGetValue(prototype.ID, out var loadedState)
            || !TryComp<ProjectileBatteryAmmoProviderComponent>(uid, out var battery)
            || !TryComp<SpriteComponent>(uid, out var sprite)
            || !_sprite.LayerMapTryGet((uid, sprite), GunVisualLayers.Base, out var layer, false))
            return;

        var state = battery.Shots > 0 ? loadedState : EmptyHunterBatteryGunState;
        if (_sprite.LayerGetRsiState((uid, sprite), layer) != state)
            _sprite.LayerSetRsiState((uid, sprite), layer, state);
    }
}
