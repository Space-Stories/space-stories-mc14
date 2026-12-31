using Content.Shared.Alert;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Hunter.CannonPack.Components;

[RegisterComponent] [NetworkedComponent] [AutoGenerateComponentState]
public sealed partial class CannonPackComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> PackPowerAlert = "STCannonPackPower";

    [DataField] [AutoNetworkedField]
    public bool CannonsDeployed;

    [ViewVariables(VVAccess.ReadWrite)] [DataField] [AutoNetworkedField]
    public float Charge = 2000f;

    [DataField]
    public float MaxCharge = 2000f;

    [DataField]
    public float RegenRate = 100f;

    [DataField]
    public float ReducedRegenRate = 100f;

    [DataField]
    public float DeployCost = 50f;

    [DataField]
    public float ShotCost = 1000f;

    [DataField]
    public SoundSpecifier DeploySound = new SoundPathSpecifier(
        "/Audio/_Stories/Weapons/pred_plasmacaster_on.ogg",
        AudioParams.Default.WithMaxDistance(5f)
    );

    [DataField]
    public SoundSpecifier RetractSound = new SoundPathSpecifier(
        "/Audio/_Stories/Weapons/pred_plasmacaster_off.ogg",
        AudioParams.Default.WithMaxDistance(5f)
    );

    [DataField] [AutoNetworkedField]
    public EntityUid? ToggleDualPlasmaCannonsAction;

    [DataField]
    public EntProtoId ToggleDualPlasmaCannonsActionId = "STActionToggleDualPlasmaCaster";

    public const string CannonSlotId = "st-cannonpack-cannon-slot";
}
