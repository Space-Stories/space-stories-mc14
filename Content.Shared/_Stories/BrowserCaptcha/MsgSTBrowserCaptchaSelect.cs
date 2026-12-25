using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.BrowserCaptcha;

public sealed class MsgSTBrowserCaptchaSelect : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public STCaptchaProvider Provider;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Provider = (STCaptchaProvider) buffer.ReadByte();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write((byte) Provider);
    }
}
