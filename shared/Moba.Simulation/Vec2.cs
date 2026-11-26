using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Điểm hoặc vectơ trên mặt phẳng bản đồ, đơn vị là đơn vị khoảng cách của game.
    /// Viết riêng thay vì dùng Vector2 của Unity hay System.Numerics để thư viện không phụ thuộc engine
    /// và tên không đụng nhau ở client.
    /// </summary>
    public readonly struct Vec2
    {
        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }

        public float Y { get; }

        public static Vec2 Zero
        {
            get { return new Vec2(0f, 0f); }
        }

        public float Length()
        {
            return (float)Math.Sqrt(X * X + Y * Y);
        }

        public static float Distance(Vec2 a, Vec2 b)
        {
            return (a - b).Length();
        }

        /// <summary>
        /// Vectơ cùng hướng, dài 1. Vectơ 0 trả về 0.
        /// </summary>
        public Vec2 Normalized()
        {
            float length = Length();
            if (length < 0.0001f)
            {
                return Zero;
            }
            return new Vec2(X / length, Y / length);
        }

        /// <summary>
        /// Đi từ <paramref name="from"/> về phía <paramref name="to"/> tối đa <paramref name="maxStep"/>, không vượt quá đích.
        /// </summary>
        public static Vec2 MoveTowards(Vec2 from, Vec2 to, float maxStep)
        {
            Vec2 delta = to - from;
            float distance = delta.Length();
            if (distance <= maxStep || distance < 0.0001f)
            {
                return to;
            }
            return from + delta * (maxStep / distance);
        }

        /// <summary>
        /// Góc hướng nhìn tính bằng radian, 0 là hướng trục X dương.
        /// </summary>
        public float Angle()
        {
            return (float)Math.Atan2(Y, X);
        }

        public static Vec2 operator +(Vec2 a, Vec2 b)
        {
            return new Vec2(a.X + b.X, a.Y + b.Y);
        }

        public static Vec2 operator -(Vec2 a, Vec2 b)
        {
            return new Vec2(a.X - b.X, a.Y - b.Y);
        }

        public static Vec2 operator *(Vec2 a, float scale)
        {
            return new Vec2(a.X * scale, a.Y * scale);
        }

        public override string ToString()
        {
            return "(" + X.ToString("0.0") + ", " + Y.ToString("0.0") + ")";
        }
    }
}
