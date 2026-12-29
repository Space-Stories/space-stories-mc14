using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Dismemberment;
using Content.Shared._Stories.Medical.Eschar;
using Content.Shared._Stories.Medical.Fractures;
using Content.Shared._Stories.Medical.Organs;
using Content.Shared._Stories.Medical.Pain;
using Content.Shared._Stories.Medical.Shrapnel;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Wounds;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.BodyZones;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(
    typeof(LocalizedBodySystem),
    typeof(LocalizedDamageSystem),
    typeof(LimbWoundsSystem),
    typeof(BleedingSystem),
    typeof(FractureSystem),
    typeof(EscharSystem),
    typeof(EmbeddedObjectsSystem),
    typeof(OrganDamageSystem),
    typeof(PainSystem),
    typeof(DismembermentSystem),
    typeof(NanopasteSystem),
    typeof(StoriesSurgerySystem))]
public sealed partial class LimbDamageComponent : Component
{
    [DataField, AutoNetworkedField]
    public BodyZone Zone = BodyZone.Chest;

    [DataField, AutoNetworkedField]
    public FixedPoint2 MaxDamage = 200;

    [DataField, AutoNetworkedField]
    public FixedPoint2 MinBrokenDamage = 30;

    [DataField, AutoNetworkedField]
    public FixedPoint2 MinEscharDamage = 30;

    [DataField, AutoNetworkedField]
    public FixedPoint2 BurnHealingThreshold = 5;

    [DataField, AutoNetworkedField]
    public FixedPoint2 Brute;

    [DataField, AutoNetworkedField]
    public FixedPoint2 Burn;

    [DataField, AutoNetworkedField]
    public bool Vital;

    [DataField, AutoNetworkedField]
    public bool CanBleedInternally = true;

    [DataField, AutoNetworkedField]
    public LimbStatusFlags Status = LimbStatusFlags.Organic;

    [DataField, AutoNetworkedField]
    public BodyZone? ParentZone;

    [DataField, AutoNetworkedField]
    public List<BodyZone> ChildZones = new();

    [DataField, AutoNetworkedField]
    public string? Encased;

    [DataField, AutoNetworkedField]
    public string? Cavity;
}
