namespace Moba.Simulation
{
    public sealed class SimEvent
    {
        public SimEventKind Kind { get; set; }

        /// <summary>Đơn vị gây ra sự kiện (người đánh, người chết, người về nhà).</summary>
        public int SourceId { get; set; }

        /// <summary>Đơn vị chịu sự kiện (người bị đánh, người hạ gục); 0 nếu không có.</summary>
        public int TargetId { get; set; }

        /// <summary>Lượng sát thương với AttackLanded; 0 với các loại khác.</summary>
        public float Amount { get; set; }
    }
}
