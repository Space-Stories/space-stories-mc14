using Content.Shared.Body.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.Body.Part
{
    /// <summary>
    ///     Defines the type of a <see cref="BodyComponent"/>.
    /// </summary>
    [Serializable, NetSerializable]
    public enum BodyPartType
    {
        Other = 0,
        Torso,
        // Stories-NewMed-Start
        Groin,
        // Stories-NewMed-End
        Head,
        Arm,
        Hand,
        Leg,
        Foot,
        Tail
    }
}
