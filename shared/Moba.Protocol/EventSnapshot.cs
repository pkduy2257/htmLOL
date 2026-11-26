namespace Moba.Protocol
{
    /// <summary>
    /// Một sự kiện trong nhịp (bắt đầu đánh, trúng đòn, chết, hồi sinh, về nhà). Kind là giá trị SimEventKind.
    /// </summary>
    public sealed class EventSnapshot
    {
        public byte Kind { get; set; }

        public int SourceId { get; set; }

        public int TargetId { get; set; }

        public float Amount { get; set; }

        public void Write(PacketWriter writer)
        {
            writer.WriteByte(Kind);
            writer.WriteInt32(SourceId);
            writer.WriteInt32(TargetId);
            writer.WriteFloat(Amount);
        }

        public static EventSnapshot Read(PacketReader reader)
        {
            EventSnapshot snapshot = new EventSnapshot();
            snapshot.Kind = reader.ReadByte();
            snapshot.SourceId = reader.ReadInt32();
            snapshot.TargetId = reader.ReadInt32();
            snapshot.Amount = reader.ReadFloat();
            return snapshot;
        }
    }
}
