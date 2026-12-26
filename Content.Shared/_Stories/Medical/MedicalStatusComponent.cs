using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical;

[Flags]
public enum ChemEffectFlags : uint
{
    None = 0,
    Inaprovaline = 1 << 0,
    Oxycodone = 1 << 1,
    Tramadol = 1 << 2,
    Paracetamol = 1 << 3,
    Peridaxon = 1 << 4,
    Quickclot = 1 << 5,
    Cardiostabilizing = 1 << 6,
    NoPain = 1 << 7,
    StunImmune = 1 << 8,
    ResistFracture = 1 << 9,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MedicalStatusComponent : Component
{
    [DataField, AutoNetworkedField]
    public ChemEffectFlags ChemEffects = ChemEffectFlags.None;

    [DataField, AutoNetworkedField]
    public float OpiateReceptorDeficiency;

    [DataField, AutoNetworkedField]
    public bool NoPermanentDamage;

    [ViewVariables]
    public Dictionary<ChemEffectFlags, TimeSpan> EffectExpirations = new();

    public bool HasChemEffect(ChemEffectFlags flag)
    {
        return (ChemEffects & flag) != 0;
    }
}
