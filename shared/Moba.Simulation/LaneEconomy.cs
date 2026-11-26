namespace Moba.Simulation
{
    /// <summary>
    /// Vàng, kinh nghiệm, cấp và thời gian hồi sinh. Gom một chỗ để cân bằng lại dễ dàng.
    /// </summary>
    public static class LaneEconomy
    {
        public const int StartingGold = 500;
        public const float PassiveGoldPerSecond = 2f;
        public const int ChampionKillGold = 300;
        public const float ChampionKillExperience = 140f;
        public const int TowerKillGold = 250;
        public const int InhibitorKillGold = 50;
        public const float InhibitorRespawnSeconds = 300f;
        public const int MaxLevel = 18;

        /// <summary>Tướng đứng trong bán kính này khi lính đối phương chết thì nhận kinh nghiệm, kể cả không ăn lính.</summary>
        public const float ExperienceShareRadius = 1600f;

        public const float FirstWaveSeconds = 20f;
        public const float WaveIntervalSeconds = 30f;
        public const int CannonEveryWaves = 3;

        /// <summary>
        /// Authentic League of Legends wave spawn cadence by match time:
        /// 00:00..14:00 -> 30s, 14:00..30:00 -> 25s, >= 30:00 -> 20s.
        /// </summary>
        public static float WaveIntervalAt(float elapsedSeconds)
        {
            if (elapsedSeconds >= 1800f)
            {
                return 20f;
            }
            if (elapsedSeconds >= 840f)
            {
                return 25f;
            }
            return WaveIntervalSeconds;
        }

        /// <summary>
        /// Authentic League of Legends siege/cannon minion cadence:
        /// < 14:00 -> every 3 waves, 14:00..25:00 -> every 2 waves, >= 25:00 -> every wave.
        /// </summary>
        public static int CannonPeriodAt(float elapsedSeconds)
        {
            if (elapsedSeconds >= 1500f)
            {
                return 1;
            }
            if (elapsedSeconds >= 840f)
            {
                return 2;
            }
            return CannonEveryWaves;
        }

        /// <summary>Tổng kinh nghiệm cần để đạt từng cấp; phần tử i là mốc của cấp i+2.</summary>
        private static readonly float[] LevelThresholds = new float[]
        {
            280f, 660f, 1140f, 1720f, 2400f, 3180f, 4060f, 5040f, 6120f,
            7300f, 8580f, 9960f, 11440f, 13020f, 14700f, 16480f, 18360f
        };

        public static int MinionGold(MinionType type)
        {
            if (type == MinionType.Caster)
            {
                return 14;
            }
            if (type == MinionType.Cannon || type == MinionType.Super)
            {
                return 60;
            }
            return 21;
        }

        public static float MinionExperience(MinionType type)
        {
            if (type == MinionType.Caster)
            {
                return 30f;
            }
            if (type == MinionType.Cannon)
            {
                return 93f;
            }
            if (type == MinionType.Super)
            {
                return 97f;
            }
            return 62f;
        }

        /// <summary>
        /// Cấp ứng với tổng kinh nghiệm.
        /// </summary>
        public static int LevelForExperience(float experience)
        {
            int level = 1;
            foreach (float threshold in LevelThresholds)
            {
                if (experience >= threshold)
                {
                    level++;
                }
            }
            return level;
        }

        /// <summary>
        /// Tổng kinh nghiệm cần để lên cấp kế tiếp; ở cấp tối đa trả về mốc của cấp tối đa.
        /// </summary>
        public static float ExperienceForNextLevel(int level)
        {
            if (level >= MaxLevel)
            {
                return LevelThresholds[LevelThresholds.Length - 1];
            }
            return LevelThresholds[level - 1];
        }

        /// <summary>
        /// Thời gian chờ hồi sinh tăng theo cấp: cấp 1 là 8 giây, mỗi cấp thêm 2 giây.
        /// </summary>
        public static float RespawnSeconds(int level)
        {
            return 6f + 2f * level;
        }
    }
}
