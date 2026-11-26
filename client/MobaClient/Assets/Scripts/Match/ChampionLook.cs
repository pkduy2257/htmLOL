using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Bộ khung hình của một tướng và cách chia chúng cho từng trạng thái: đứng (vòng lặp), chạy (đổi chân), đánh, dùng chiêu.
    /// Tướng dùng tranh gốc có thể có nhiều khung đứng (Zed có sáu khung nghiêng ngang theo hoạt ảnh gốc, không kèm phần bóng). Khung đánh và dùng chiêu của tranh gốc
    /// quay về một phía; khi tướng quay mặt về phía ngược lại thì dùng bản lật gương nếu có.
    /// </summary>
    public sealed class ChampionLook
    {
        public Texture2D[] Frames;
        public int IdleStart;
        public int IdleCount;
        public float IdleFps;
        public int WalkStart;
        public int WalkCount;
        public int Attack;
        public int Cast;

        /// <summary>Khung đánh và dùng chiêu lật gương; -1 nếu tướng không có (luôn dùng khung gốc).</summary>
        public int AttackMirror = -1;
        public int CastMirror = -1;

        /// <summary>Tranh gốc của khung đánh và dùng chiêu quay sang phải trên màn hình (Zed, Lee Sin) hay sang trái (Yasuo lao tới bên trái trong tranh).</summary>
        public bool ArtFacesRight = true;

        /// <summary>Tờ khung nhiều hướng kết xuất từ mô hình 3D; khác null thì dùng nó thay cho các khung trên (không cần lật gương).</summary>
        public DirectionalSheet Sheet;
    }
}
