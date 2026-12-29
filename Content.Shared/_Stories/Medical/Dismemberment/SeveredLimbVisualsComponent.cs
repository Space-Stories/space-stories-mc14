using Content.Shared._Stories.Medical.BodyZones;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Dismemberment;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class SeveredLimbVisualsComponent : Component
{
    [DataField, AutoNetworkedField]
    public BodyZone Zone = BodyZone.Head;

    [DataField, AutoNetworkedField]
    public Color SkinColor = Color.White;

    [DataField, AutoNetworkedField]
    public Color EyeColor = Color.Black;

    [DataField, AutoNetworkedField]
    public string? HairStyleId;

    [DataField, AutoNetworkedField]
    public Color HairColor = Color.Black;

    [DataField, AutoNetworkedField]
    public string? FacialHairStyleId;

    [DataField, AutoNetworkedField]
    public Color FacialHairColor = Color.Black;

    [DataField, AutoNetworkedField]
    public bool HasChildExtremity;

    [DataField, AutoNetworkedField]
    public bool IsRobot;

    [DataField, AutoNetworkedField]
    public byte BruteLevel;

    [DataField, AutoNetworkedField]
    public byte BurnLevel;
}
