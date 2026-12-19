using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.LobbyCaptcha;

public sealed class MsgSTCaptchaResult : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public bool Success;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Success = buffer.ReadBoolean();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Success);
    }
}
