using Robust.Shared.GameStates;

namespace Content.Shared._Stories.TTS;

[RegisterComponent, NetworkedComponent]
public sealed partial class TTSComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("voice")]
    public string? VoicePrototypeId { get; set; }
}
