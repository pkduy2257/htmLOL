using Moba.Protocol;
using Moba.Simulation;
using NUnit.Framework;

namespace Moba.Client.Tests
{
    /// <summary>
    /// Chạy lại vài kiểm tra của thư viện dùng chung bằng trình biên dịch và runtime của Unity,
    /// để bắt sớm code chỉ chạy được trên .NET 10 mà Unity (C# 9, IL2CPP) không hiểu.
    /// </summary>
    public sealed class SharedLibraryTests
    {
        [Test]
        public void Ping_GhiRoiDoc_GiuNguyenDuLieu()
        {
            PingMessage original = new PingMessage();
            original.Sequence = 4000000000;
            original.ClientTimeMs = -123456789012;

            byte[] bytes = original.ToBytes();
            PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
            MessageType type = reader.ReadMessageType();
            PingMessage copy = PingMessage.ReadBody(reader);

            Assert.AreEqual(MessageType.Ping, type);
            Assert.AreEqual(original.Sequence, copy.Sequence);
            Assert.AreEqual(original.ClientTimeMs, copy.ClientTimeMs);
        }

        [Test]
        public void TickClock_OneSecond_RunsConfiguredTicksPerSecond()
        {
            TickClock clock = new TickClock(SimulationSettings.TicksPerSecond, SimulationSettings.MaxTicksPerAdvance);

            int totalTicks = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                totalTicks += clock.Advance(1.0 / 60);
            }

            Assert.AreEqual(SimulationSettings.TicksPerSecond, totalTicks);
        }
    }
}
