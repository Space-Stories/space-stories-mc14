using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Snowfall;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SnowDriftSystem))]
public sealed partial class SnowDriftComponent : Component
{
    [DataField, AutoNetworkedField]
    public float MarineSpeedModifier = 0.55f;

    [DataField, AutoNetworkedField]
    public float XenoSpeedModifier = 0.80f;

    [DataField, AutoNetworkedField]
    public TimeSpan XenoClearDelay = TimeSpan.FromSeconds(0.25);

    [DataField, AutoNetworkedField]
    public TimeSpan HandClearDelay = TimeSpan.FromSeconds(10);

    [DataField, AutoNetworkedField]
    public TimeSpan ShovelClearDelay = TimeSpan.FromSeconds(2);

    [DataField, AutoNetworkedField]
    public EntProtoId SnowballPrototype = "STSnowball";

    [DataField, AutoNetworkedField]
    public TimeSpan SnowballMakeDelay = TimeSpan.FromSeconds(0.6);

    [DataField, AutoNetworkedField]
    public float MeltDuration = 4f;

    [DataField]
    [Access(Other = AccessPermissions.ReadWrite)]
    public float MeltProgress;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? ClearSound = new SoundPathSpecifier("/Audio/Effects/Footsteps/snowstep3.ogg");
}
