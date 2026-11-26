using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Kết quả tính một lần mua: cần trả bao nhiêu vàng sau khi trừ linh kiện đang có, và những ô túi đồ bị lấy làm linh kiện.
    /// Client dùng để hiện giá thật, server dùng để trừ vàng và đổi ô, nên hai bên luôn cùng một con số.
    /// </summary>
    public sealed class PurchasePlan
    {
        /// <summary>Vàng phải trả thật sự (giá món trừ giá các linh kiện đang có).</summary>
        public int Cost { get; set; }

        /// <summary>Ô bị lấy một cái linh kiện; ô xuất hiện hai lần nghĩa là lấy hai cái.</summary>
        public List<int> ConsumedSlots { get; } = new List<int>();
    }
}
