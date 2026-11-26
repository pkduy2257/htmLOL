using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Đổi tọa độ luật chơi (đơn vị game, mặt phẳng X-Y) sang không gian Unity (mét, mặt đất là mặt phẳng X-Z).
    /// 100 đơn vị game bằng 1 mét, nên hành lang dài 6400 đơn vị thành 64 mét. Mặt đất của trận là tranh pixel đường giữa thật
    /// (xem <see cref="PixelMap"/>), nên đường giữa chạy chéo 45 độ trên mặt đất như bản đồ gốc: trục X của luật chơi (từ căn cứ xanh sang
    /// căn cứ đỏ) là hướng chéo lên bên phải, trục Y quay sang trái hướng chạy, gốc (0, 0) đặt ở điểm ảnh gốc hành lang của tranh.
    /// </summary>
    public static class WorldScale
    {
        public const float UnitsPerMeter = 100f;

        /// <summary>Góc của đường giữa trên mặt đất so với trục X của thế giới (ngang màn hình), tính bằng độ.</summary>
        public const float LaneAngleDegrees = 45f;

        private static readonly float cosine = Mathf.Cos(LaneAngleDegrees * Mathf.Deg2Rad);
        private static readonly float sine = Mathf.Sin(LaneAngleDegrees * Mathf.Deg2Rad);

        /// <summary>Gốc hành lang (luật chơi 0, 0) trong thế giới, đổi từ điểm ảnh gốc hành lang của tranh mặt đất.</summary>
        public static Vector3 LaneOrigin
        {
            get { return new Vector3(PixelMap.PixelToWorldX(PixelMap.LaneOriginPixelX), 0f, PixelMap.PixelToWorldZ(PixelMap.LaneOriginPixelY)); }
        }

        public static Vector3 ToWorld(float x, float y)
        {
            float along = x / UnitsPerMeter;
            float sideways = y / UnitsPerMeter;
            return LaneOrigin + new Vector3(along * cosine - sideways * sine, 0f, along * sine + sideways * cosine);
        }

        public static Vector2 ToSimulation(Vector3 world)
        {
            Vector3 offset = world - LaneOrigin;
            float along = offset.x * cosine + offset.z * sine;
            float sideways = -offset.x * sine + offset.z * cosine;
            return new Vector2(along * UnitsPerMeter, sideways * UnitsPerMeter);
        }

        public static float ToMeters(float gameUnits)
        {
            return gameUnits / UnitsPerMeter;
        }

        /// <summary>
        /// Hướng nhìn của luật chơi (radian, 0 là trục X của hành lang) thành góc quay quanh trục Y của Unity (độ), có cộng góc chéo của hành lang.
        /// </summary>
        public static Quaternion ToRotation(float facing)
        {
            return Quaternion.Euler(0f, 90f - (facing * Mathf.Rad2Deg + LaneAngleDegrees), 0f);
        }
    }
}
