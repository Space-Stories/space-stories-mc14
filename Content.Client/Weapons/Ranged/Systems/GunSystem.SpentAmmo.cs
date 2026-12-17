using Content.Client.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Client.GameObjects;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private void InitializeSpentAmmo()
    {
        SubscribeLocalEvent<SpentAmmoVisualsComponent, AppearanceChangeEvent>(OnSpentAmmoAppearance);
    }

    private void OnSpentAmmoAppearance(EntityUid uid, SpentAmmoVisualsComponent component, ref AppearanceChangeEvent args)
    {
        var sprite = args.Sprite;
        if (sprite == null) return;

        // Stories-SpentAmmoPrediction-Start
        var spent = args.AppearanceData.TryGetValue(AmmoVisuals.Spent, out var varSpent) && (bool) varSpent;
        string state;

        if (spent)
        {
            state = component.Suffix ? $"{component.State}-spent" : "spent";
            _sprite.RemoveLayer((uid, sprite), AmmoVisualLayers.Tip, false);
        }
        else
        {
            state = component.State;
        }

        _sprite.LayerSetRsiState((uid, sprite), AmmoVisualLayers.Base, state);
        // Stories-SpentAmmoPrediction-End
    }
}
