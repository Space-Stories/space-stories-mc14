using Content.Shared.Actions;
using Content.Shared.Alert;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Hunter.PowerArmor;

[RegisterComponent]
[NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class PowerArmorComponent : Component
{
    [DataField] [AutoNetworkedField]
    public bool ApBoostActive;

    [DataField]
    public int ApBoostBulletArmor = 40;

    [DataField]
    public float ApBoostPowerCost = 125f;

    [DataField]
    public float ApBoostTickInterval = 2f;

    [DataField] [AutoNetworkedField]
    public float ApBoostTickTimer;

    [DataField]
    public ProtoId<AlertPrototype> ApBoostAlert = "STPowerArmorApBoost";

    [DataField] [AutoNetworkedField]
    public EntityUid? ToggleApBoostAction;

    [DataField]
    public EntProtoId ToggleApBoostActionId = "STActionTogglePowerArmorApBoost";

    [DataField]
    public SoundSpecifier ApBoostOnSound = new SoundPathSpecifier(
        "/Audio/_Stories/Items/pred_bracer.ogg",
        AudioParams.Default.WithMaxDistance(5f)
    );

    [DataField]
    public SoundSpecifier ApBoostOffSound = new SoundPathSpecifier(
        "/Audio/_Stories/Items/pred_bracer.ogg",
        AudioParams.Default.WithMaxDistance(5f)
    );
}
