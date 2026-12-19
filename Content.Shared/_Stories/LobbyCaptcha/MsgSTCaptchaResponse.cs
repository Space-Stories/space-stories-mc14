using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.LobbyCaptcha;

public sealed class MsgSTCaptchaResponse : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public Guid ChallengeId;
    public string Answer = string.Empty;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        var guidBytes = buffer.ReadBytes(16);
        ChallengeId = new Guid(guidBytes);
        Answer = buffer.ReadString();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(ChallengeId.ToByteArray());
        buffer.Write(Answer);
    }
}
