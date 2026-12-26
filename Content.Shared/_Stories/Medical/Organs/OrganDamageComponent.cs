using Content.Shared._Stories.Medical.BodyZones;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Organs;

[Serializable, NetSerializable]
public enum OrganKind : byte
{
    Heart,
    Lungs,
    Liver,
    Kidneys,
    Brain,
    Eyes,
}

[Serializable, NetSerializable]
public enum OrganStatus : byte
{
    Healthy = 0,
    Bruised = 1,
    Broken = 2,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OrganDamageComponent : Component
{
    [DataField, AutoNetworkedField]
    public OrganKind Kind = OrganKind.Heart;

    [DataField, AutoNetworkedField]
    public BodyZone Zone = BodyZone.Chest;

    [DataField, AutoNetworkedField]
    public float Damage;

    [DataField, AutoNetworkedField]
    public float MinBruisedDamage = 10f;

    [DataField, AutoNetworkedField]
    public float MinBrokenDamage = 30f;

    [DataField, AutoNetworkedField]
    public float MaxDamage = 60f;

    [DataField, AutoNetworkedField]
    public bool Vital;

    [DataField, AutoNetworkedField]
    public bool Robot;

    public OrganStatus Status
    {
        get
        {
            if (Damage >= MinBrokenDamage)
                return OrganStatus.Broken;
            if (Damage >= MinBruisedDamage)
                return OrganStatus.Bruised;
            return OrganStatus.Healthy;
        }
    }
}
