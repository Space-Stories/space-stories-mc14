using Content.Shared._RMC14.Dialog;
using Robust.Shared.Serialization;

namespace Content.Shared._RMC14.Xenocult;

[Serializable, NetSerializable]
public sealed record XenocultHivemindInputEvent(string Message = "") : DialogInputEvent(Message);
