using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Ba hàng mảnh ngọc bổ trợ ở cuối trang ngọc (tấn công, linh hoạt, phòng thủ), mỗi hàng chọn một trong ba. Mã mảnh theo game gốc;
    /// một mã có thể xuất hiện ở hai hàng (Sức Mạnh Thích Ứng ở hàng tấn công và linh hoạt, Máu Theo Cấp ở hàng linh hoạt và phòng thủ).
    /// Con số: Sức Mạnh Thích Ứng +9, Tốc Độ Đánh +10%, Hồi Kỹ Năng +8, Tốc Độ Di Chuyển +2%, Máu Theo Cấp 10 đến 180 (theo cấp),
    /// Máu +65, Kháng Làm Chậm +10% (phần kháng hiệu ứng khống chế chưa có vì trận không có thời lượng khống chế thay đổi được).
    /// Mã 0 là chưa chọn mảnh nào ở hàng đó (hợp lệ, không có hiệu ứng).
    /// </summary>
    public static class RuneShards
    {
        public const int AdaptiveForce = 5008;
        public const int AttackSpeed = 5005;
        public const int AbilityHaste = 5007;
        public const int MoveSpeed = 5010;
        public const int HealthScaling = 5001;
        public const int Health = 5011;
        public const int Tenacity = 5013;

        private static readonly int[][] rows = new int[][]
        {
            new int[] { AdaptiveForce, AttackSpeed, AbilityHaste },
            new int[] { AdaptiveForce, MoveSpeed, HealthScaling },
            new int[] { Health, Tenacity, HealthScaling }
        };

        /// <summary>Số hàng mảnh ngọc (bằng <see cref="RunePage.ShardCount"/>).</summary>
        public static int RowCount
        {
            get { return rows.Length; }
        }

        /// <summary>Ba lựa chọn của một hàng (0 đến 2), theo thứ tự hiển thị.</summary>
        public static int[] Options(int row)
        {
            return rows[row];
        }

        /// <summary>Mảnh mặc định của một hàng: lựa chọn đầu tiên.</summary>
        public static int DefaultOf(int row)
        {
            return rows[row][0];
        }

        /// <summary>Mã mảnh có hợp lệ ở hàng này không; 0 (chưa chọn) cũng hợp lệ.</summary>
        public static bool IsValid(int row, int shardId)
        {
            if (shardId == 0)
            {
                return true;
            }
            foreach (int option in rows[row])
            {
                if (option == shardId)
                {
                    return true;
                }
            }
            return false;
        }

        public static string Name(int shardId)
        {
            if (shardId == AdaptiveForce)
            {
                return "Sức Mạnh Thích Ứng";
            }
            if (shardId == AttackSpeed)
            {
                return "Tốc Độ Đánh";
            }
            if (shardId == AbilityHaste)
            {
                return "Điểm Hồi Kỹ Năng";
            }
            if (shardId == MoveSpeed)
            {
                return "Tốc Độ Di Chuyển";
            }
            if (shardId == HealthScaling)
            {
                return "Máu Theo Cấp";
            }
            if (shardId == Health)
            {
                return "Máu";
            }
            if (shardId == Tenacity)
            {
                return "Kháng Làm Chậm";
            }
            return string.Empty;
        }

        public static string Description(int shardId)
        {
            if (shardId == AdaptiveForce)
            {
                return "+9 Sức Mạnh Thích Ứng.";
            }
            if (shardId == AttackSpeed)
            {
                return "+10% Tốc Độ Đánh.";
            }
            if (shardId == AbilityHaste)
            {
                return "+8 Điểm Hồi Kỹ Năng.";
            }
            if (shardId == MoveSpeed)
            {
                return "+2.5% Tốc Độ Di Chuyển.";
            }
            if (shardId == HealthScaling)
            {
                return "+10 - 180 Máu (theo cấp).";
            }
            if (shardId == Health)
            {
                return "+65 Máu.";
            }
            if (shardId == Tenacity)
            {
                return "+15% Kháng Hiệu Ứng & Kháng Làm Chậm.";
            }
            return string.Empty;
        }

        /// <summary>Máu tăng theo cấp của Máu Theo Cấp: nội suy tuyến tính từ 10 (cấp 1) tới 180 (cấp 18).</summary>
        public static float HealthScalingAt(int level)
        {
            int clamped = Math.Max(1, Math.Min(LaneEconomy.MaxLevel, level));
            float progress = (float)(clamped - 1) / (LaneEconomy.MaxLevel - 1);
            return 10f + (180f - 10f) * progress;
        }
    }
}
