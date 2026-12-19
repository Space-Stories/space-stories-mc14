using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.LobbyCaptcha;

public sealed class MsgSTCaptchaChallenge : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public Guid ChallengeId;
    public ushort FrameWidth;
    public ushort FrameHeight;
    public byte FrameCount;
    public byte Fps;
    public byte[] FramesBitPacked = Array.Empty<byte>();
    public int AttemptsLeft;
    public bool IsRetry;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        var guidBytes = buffer.ReadBytes(16);
        ChallengeId = new Guid(guidBytes);

        FrameWidth = buffer.ReadUInt16();
        FrameHeight = buffer.ReadUInt16();
        FrameCount = buffer.ReadByte();
        Fps = buffer.ReadByte();

        if (FrameWidth is 0 or > 256 || FrameHeight is 0 or > 128 || FrameCount is 0 or > 60)
            throw new InvalidOperationException($"Invalid captcha dimensions: {FrameWidth}x{FrameHeight}x{FrameCount}");

        var expectedBytes = (FrameWidth * FrameHeight * FrameCount + 7) / 8;
        var length = buffer.ReadVariableInt32();
        if (length != expectedBytes || length > 65536)
            throw new InvalidOperationException($"Invalid captcha payload length: {length} (expected {expectedBytes})");

        FramesBitPacked = buffer.ReadBytes(length);
        AttemptsLeft = buffer.ReadInt32();
        IsRetry = buffer.ReadBoolean();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(ChallengeId.ToByteArray());
        buffer.Write(FrameWidth);
        buffer.Write(FrameHeight);
        buffer.Write(FrameCount);
        buffer.Write(Fps);
        buffer.WriteVariableInt32(FramesBitPacked.Length);
        buffer.Write(FramesBitPacked);
        buffer.Write(AttemptsLeft);
        buffer.Write(IsRetry);
    }
}
