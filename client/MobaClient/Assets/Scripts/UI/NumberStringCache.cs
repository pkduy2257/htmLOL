using System.Globalization;
using UnityEngine;

namespace Moba.Client.UI
{
    /// <summary>
    /// Zero-GC pre-warmed string cache for high-frequency combat numbers, HUD stats,
    /// cooldown timers, percentages, and clock digits [STEP-06A Leverage 4].
    /// Eliminates hot-loop ToString() heap allocations at 144+ Hz.
    /// </summary>
    public static class NumberStringCache
    {
        private const int MaxInt = 9999;
        private const int MaxTenths = 999; // 0.0 .. 99.9

        private static readonly string[] ints = new string[MaxInt + 1];
        private static readonly string[] twoDigits = new string[100];
        private static readonly string[] percents = new string[101];
        private static readonly string[] tenths = new string[MaxTenths + 1];
        private static readonly string[] plusInts = new string[1000];
        private static readonly string[] minusInts = new string[1000];
        private static readonly string[] goldPlus = new string[500];
        private static bool initialized;

        public static void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;

            for (int i = 0; i <= MaxInt; i++)
            {
                ints[i] = i.ToString(CultureInfo.InvariantCulture);
            }
            for (int i = 0; i < 100; i++)
            {
                twoDigits[i] = i < 10 ? ("0" + ints[i]) : ints[i];
            }
            for (int i = 0; i <= 100; i++)
            {
                percents[i] = ints[i] + "%";
            }
            for (int i = 0; i <= MaxTenths; i++)
            {
                int whole = i / 10;
                int frac = i % 10;
                tenths[i] = ints[whole] + "." + ints[frac];
            }
            for (int i = 0; i < plusInts.Length; i++)
            {
                plusInts[i] = "+" + ints[i];
                minusInts[i] = "-" + ints[i];
            }
            for (int i = 0; i < goldPlus.Length; i++)
            {
                goldPlus[i] = "+" + ints[i] + "g";
            }
        }

        public static string Int(int value)
        {
            EnsureInitialized();
            if (value >= 0 && value <= MaxInt)
            {
                return ints[value];
            }
            if (value < 0 && -value < minusInts.Length)
            {
                return minusInts[-value];
            }
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static string TwoDigit(int value)
        {
            EnsureInitialized();
            if (value >= 0 && value < 100)
            {
                return twoDigits[value];
            }
            return value.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string Percent(int value)
        {
            EnsureInitialized();
            int clamped = Mathf.Clamp(value, 0, 100);
            return percents[clamped];
        }

        public static string PlusInt(int value)
        {
            EnsureInitialized();
            if (value >= 0 && value < plusInts.Length)
            {
                return plusInts[value];
            }
            return "+" + Int(value);
        }

        public static string GoldPlus(int value)
        {
            EnsureInitialized();
            if (value >= 0 && value < goldPlus.Length)
            {
                return goldPlus[value];
            }
            return "+" + Int(value) + "g";
        }

        public static string Tenths(float value)
        {
            EnsureInitialized();
            int idx = Mathf.RoundToInt(Mathf.Clamp(value, 0f, 99.9f) * 10f);
            if (idx >= 0 && idx <= MaxTenths)
            {
                return tenths[idx];
            }
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static string Cooldown(float seconds)
        {
            EnsureInitialized();
            if (seconds <= 0.05f)
            {
                return string.Empty;
            }
            if (seconds < 10f)
            {
                return Tenths(seconds);
            }
            return Int(Mathf.CeilToInt(seconds));
        }
    }
}
