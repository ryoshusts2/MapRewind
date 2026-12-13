using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace MapRewind;

// 定义一个原版引擎认识的网络数据包
public struct RewindNetMessage : INetMessage
{
    public int TargetIndex; // 你要回溯的目标节点索引

    // 网络传输必须的属性
    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable; // 必须可靠传输
    public LogLevel LogLevel => LogLevel.Info;
    public bool ShouldBuffer => false;

    // 序列化（写入网络包）
    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(TargetIndex);
    }

    // 反序列化（读取网络包）
    public void Deserialize(PacketReader reader)
    {
        TargetIndex = reader.ReadInt();
    }
}