using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Power;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedRMCPowerSystem))]
public sealed partial class RMCAreaPowerComponent : Component
{
    [ViewVariables]
    public HashSet<EntityUid> Apcs = new();

    // Stories-ZLevels-Start
    [ViewVariables]
    public EntityUid? CanonicalArea;
    // Stories-ZLevels-End

    [ViewVariables]
    public HashSet<EntityUid> EquipmentReceivers = new();

    [ViewVariables]
    public HashSet<EntityUid> LightingReceivers = new();

    [ViewVariables]
    public HashSet<EntityUid> EnvironmentReceivers = new();

    [DataField, AutoNetworkedField]
    public int[] Load = new int[Enum.GetValues<RMCPowerChannel>().Length];

    /// <summary>
    /// Transient load charged once by the next server power update.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int OneOffLoad;
}
