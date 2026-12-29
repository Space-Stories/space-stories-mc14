using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.BrowserCaptcha;

public sealed class MsgSTBrowserCaptchaRequired : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public List<STCaptchaProvider> Providers = new();

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        var count = buffer.ReadByte();
        if (count > 16)
            count = 16;

        Providers = new List<STCaptchaProvider>(count);
        for (var i = 0; i < count; i++)
        {
            Providers.Add((STCaptchaProvider) buffer.ReadByte());
        }
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        var count = (byte) Math.Min(Providers.Count, 16);
        buffer.Write(count);
        for (var i = 0; i < count; i++)
        {
            buffer.Write((byte) Providers[i]);
        }
    }
}
