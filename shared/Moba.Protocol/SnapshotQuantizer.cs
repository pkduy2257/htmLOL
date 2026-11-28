using System;

namespace Moba.Protocol
{
    /// <summary>
    /// Safe 16-bit quantization helpers for 60 Hz Delta Binary Snapshots [STEP-06B].
    /// - Map X spans BaseMinX (-3250) to BaseMaxX (+17650): centered at CoordCenterX = 7200f with 0.5u step
    ///   covers [-9184u, +23583.5u] inside Int16 with zero overflow and max error &lt;= 0.25u (&lt; 0.5u).
    /// - Map Y centered at 0f with 0.5u step covers [-16384u, +16383.5u] inside Int16 with max error &lt;= 0.25u.
    /// - Facing angle normalized to [-pi, pi] quantized to Int16 (~0.000096 rad error).
    /// - Health/MaxHealth/Shield quantized to UInt16 (1 HP precision up to 65534; sentinel 65535 falls back to float32).
    /// </summary>
    public static class SnapshotQuantizer
    {
        public const float CoordCenterX = 7200f;
        public const float CoordCenterY = 0f;
        public const float CoordScale = 2f; // 0.5 simulation units per tick (0.005 m)
        public const float InvCoordScale = 0.5f;

        private const float Pi = 3.14159265358979323846f;
        private const float TwoPi = 6.28318530717958647692f;
        private const float AngleScale = 32767f / Pi;
        private const float InvAngleScale = Pi / 32767f;
        private const ushort LargeFloatSentinel = 65535;

        public static short QuantizeX(float worldX)
        {
            float scaled = (worldX - CoordCenterX) * CoordScale;
            if (scaled >= short.MaxValue) return short.MaxValue;
            if (scaled <= short.MinValue) return short.MinValue;
            return (short)Math.Round(scaled);
        }

        public static float DequantizeX(short qx)
        {
            return CoordCenterX + qx * InvCoordScale;
        }

        public static short QuantizeY(float worldY)
        {
            float scaled = (worldY - CoordCenterY) * CoordScale;
            if (scaled >= short.MaxValue) return short.MaxValue;
            if (scaled <= short.MinValue) return short.MinValue;
            return (short)Math.Round(scaled);
        }

        public static float DequantizeY(short qy)
        {
            return CoordCenterY + qy * InvCoordScale;
        }

        public static short QuantizeAngle(float radians)
        {
            float wrapped = radians % TwoPi;
            if (wrapped > Pi) wrapped -= TwoPi;
            else if (wrapped < -Pi) wrapped += TwoPi;
            float scaled = wrapped * AngleScale;
            if (scaled >= 32767f) return 32767;
            if (scaled <= -32767f) return -32767;
            return (short)Math.Round(scaled);
        }

        public static float DequantizeAngle(short qa)
        {
            return qa * InvAngleScale;
        }

        public static ushort QuantizeTimer(float seconds)
        {
            if (seconds <= 0f) return 0;
            float centis = seconds * 100f;
            if (centis >= ushort.MaxValue) return ushort.MaxValue;
            return (ushort)Math.Round(centis);
        }

        public static float DequantizeTimer(ushort qt)
        {
            return qt * 0.01f;
        }

        public static void WriteCompactNonNegFloat(PacketWriter writer, float value)
        {
            if (value <= 0f)
            {
                writer.WriteUInt16(0);
                return;
            }
            if (value < 65534.5f)
            {
                writer.WriteUInt16((ushort)Math.Round(value));
                return;
            }
            writer.WriteUInt16(LargeFloatSentinel);
            writer.WriteFloat(value);
        }

        public static float ReadCompactNonNegFloat(PacketReader reader)
        {
            ushort raw = reader.ReadUInt16();
            if (raw == LargeFloatSentinel)
            {
                return reader.ReadFloat();
            }
            return raw;
        }

        public static bool HealthChanged(float a, float b)
        {
            if (a >= 65534.5f || b >= 65534.5f)
            {
                return Math.Abs(a - b) >= 0.5f;
            }
            int qa = a <= 0f ? 0 : (int)Math.Round(a);
            int qb = b <= 0f ? 0 : (int)Math.Round(b);
            return qa != qb;
        }
    }
}
