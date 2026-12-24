using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.BrowserCaptcha;

public sealed class MsgSTBrowserCaptchaUrl : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public STCaptchaProvider Provider;
    public string Url = string.Empty;
    public string Error = string.Empty;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Provider = (STCaptchaProvider) buffer.ReadByte();
        Url = buffer.ReadString();
        Error = buffer.ReadString();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write((byte) Provider);
        buffer.Write(Url);
        buffer.Write(Error);
    }
}
