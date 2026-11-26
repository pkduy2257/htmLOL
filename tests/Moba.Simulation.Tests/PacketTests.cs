using System.IO;
using Moba.Protocol;

namespace Moba.Simulation.Tests;

public sealed class PacketTests
{
    [Fact]
    public void Ping_GhiRoiDoc_GiuNguyenDuLieu()
    {
        PingMessage original = new PingMessage();
        original.Sequence = 4000000000;
        original.ClientTimeMs = -123456789012;

        byte[] bytes = original.ToBytes();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
        MessageType type = reader.ReadMessageType();
        PingMessage copy = PingMessage.ReadBody(reader);

        Assert.Equal(MessageType.Ping, type);
        Assert.Equal(original.Sequence, copy.Sequence);
        Assert.Equal(original.ClientTimeMs, copy.ClientTimeMs);
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void Pong_GhiRoiDoc_GiuNguyenDuLieu()
    {
        PongMessage original = new PongMessage();
        original.Sequence = 7;
        original.ClientTimeMs = 1000;
        original.ServerTimeMs = 1792000000000;

        byte[] bytes = original.ToBytes();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
        MessageType type = reader.ReadMessageType();
        PongMessage copy = PongMessage.ReadBody(reader);

        Assert.Equal(MessageType.Pong, type);
        Assert.Equal(original.Sequence, copy.Sequence);
        Assert.Equal(original.ClientTimeMs, copy.ClientTimeMs);
        Assert.Equal(original.ServerTimeMs, copy.ServerTimeMs);
    }

    [Fact]
    public void MatchStarted_GhiRoiDoc_GiuNguyenBoNgocCuaMoiTuong()
    {
        MatchStartedMessage original = new MatchStartedMessage();
        original.MatchId = "tran-1";
        original.MyUnitId = 3;
        original.MyTeam = 2;
        original.FirstBloodWins = true;
        original.Loadouts.Add(new MatchLoadout { UnitId = 3, PrimaryTree = 8000, SecondaryTree = 8400, Keystone = 8005 });
        original.Loadouts.Add(new MatchLoadout { UnitId = 4, PrimaryTree = 0, SecondaryTree = 0, Keystone = 0 });

        byte[] bytes = original.ToBytes();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
        MessageType type = reader.ReadMessageType();
        MatchStartedMessage copy = MatchStartedMessage.ReadBody(reader);

        Assert.Equal(MessageType.MatchStarted, type);
        Assert.Equal(original.MyUnitId, copy.MyUnitId);
        Assert.Equal(2, copy.Loadouts.Count);
        Assert.Equal(8005, copy.Loadouts[0].Keystone);
        Assert.Equal(8400, copy.Loadouts[0].SecondaryTree);
        Assert.Equal(0, copy.Loadouts[1].PrimaryTree);
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void MatchStarted_SoBoNgocVuotGioiHan_NemInvalidDataException()
    {
        MatchStartedMessage original = new MatchStartedMessage();
        original.MatchId = "tran-2";
        for (int index = 0; index <= MatchStartedMessage.MaxLoadouts; index++)
        {
            original.Loadouts.Add(new MatchLoadout { UnitId = index });
        }

        byte[] bytes = original.ToBytes();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
        reader.ReadMessageType();

        Assert.Throws<InvalidDataException>(() => MatchStartedMessage.ReadBody(reader));
    }

    [Fact]
    public void Doc_GoiThieuByte_NemInvalidDataException()
    {
        byte[] bytes = new PingMessage().ToBytes();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length - 1);
        reader.ReadMessageType();

        Assert.Throws<InvalidDataException>(() => PingMessage.ReadBody(reader));
    }

    [Fact]
    public void Doc_LoaiGoiKhongTonTai_NemInvalidDataException()
    {
        byte[] bytes = new byte[] { 250 };
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);

        Assert.Throws<InvalidDataException>(() => reader.ReadMessageType());
    }
}
