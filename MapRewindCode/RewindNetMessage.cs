using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport; // 核心修复：补充这个命名空间

namespace MapRewind;

public struct RewindNetMessage : INetMessage
{
    public int TargetIndex;

    // 必须实现 INetMessage 的接口
    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable; 
    public LogLevel LogLevel => LogLevel.Info;
    public bool ShouldBuffer => false;

    // 序列化（打包数据）
    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(TargetIndex);
    }

    // 反序列化（解包数据）
    public void Deserialize(PacketReader reader)
    {
        TargetIndex = reader.ReadInt();
    }
}