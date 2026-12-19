using Robust.Shared.Audio;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Stories.Hunter.PlasmaLance;

[RegisterComponent, NetworkedComponent]
public sealed partial class PlasmaLanceComponent : Component
{
    [DataField(required: true)]
    public float BaseDamage = 150f;

    [DataField(required: true)]
    public float HumanoidBonusDamage = 150f;

    [DataField(required: true)]
    public int DamageForce = 100;

    [DataField(required: true)]
    public TimeSpan WeakenTime = TimeSpan.FromSeconds(3);

    [DataField(required: true)]
    public TimeSpan ParalyzeTime = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier FireSound = new SoundPathSpecifier("/Audio/_Stories/Weapons/pred_plasmacaster_fire.ogg");

    [DataField]
    public SoundSpecifier ImpactSound = new SoundPathSpecifier("/Audio/_Stories/Weapons/pulse.ogg");
}
