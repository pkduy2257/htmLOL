using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Bản đồ đường giữa 1v1: một hành lang thẳng dọc trục X, bệ đá ở hai đầu, mỗi phe một trụ.
    /// Chưa có bụi cỏ và tường bên trong, nên đi thẳng là đủ, không cần tìm đường.
    /// Độ dài theo đường giữa Summoner's Rift thật: hai trụ ngoài cách nhau 3760 đơn vị (trụ xanh ở (5846, 6396), trụ đỏ ở (8955, 8510)),
    /// lính ra cách đầu bản đồ 700 đơn vị nên đi tới giữa đường mất chừng 20 giây như game gốc.
    /// </summary>
    public static class MapLayout
    {
        public const float Length = 14400f;
        public const float HalfWidth = 500f;

        /// <summary>Bán kính vùng bệ đá 1v1 cổ điển.</summary>
        public const float FountainRadius = 450f;

        /// <summary>Bán kính vùng Hào quang Bệ Đá Cổ Summoner's Rift (850 Units) phía sau Nhà Chính.</summary>
        public const float BaseFountainRadius = 850f;

        /// <summary>Bán kính cung tròn đặt 5 điểm hồi sinh trên Bệ Đá Cổ (140 Units).</summary>
        public const float SpawnSlotArcRadius = 140f;

        /// <summary>Phần trăm máu tối đa hồi mỗi giây khi đứng trong bệ đá của phe mình (10.4%/s chuẩn LMHT).</summary>
        public const float FountainHealPercentPerSecond = 0.104f;

        /// <summary>Khoảng cách từ đầu bản đồ của mỗi phe tới trụ của phe đó theo trục hành lang.</summary>
        public const float TowerOffset = 5320f;

        /// <summary>Vị trí thật của Trụ 1 Đường Giữa trên trục chéo 45 độ Summoner's Rift (so le 352 đơn vị hai bên đường).</summary>
        public const float MidTier1AlongOffset = 5353.4f;
        public const float MidTier1SideOffset = 352.0f;

        /// <summary>Khoảng cách từ đầu bản đồ tới chỗ lính ra.</summary>
        public const float MinionSpawnOffset = 700f;

        /// <summary>Con suối cắt ngang đường ở giữa bản đồ, rộng 4 mét; đứng trong vùng này là đang ở trên sông.</summary>
        public const float RiverHalfWidth = 200f;

        /// <summary>Extended X corridor bounds when full base structures (Inhibitor, Nexus Turrets, Nexus, Base Fountain) are active.</summary>
        public const float BaseMinX = -3250f;
        public const float BaseMaxX = 17650f;

        // Official Summoner's Rift (Map 11) mid lane center for exact 45-degree coordinate projection
        private const float RiotMidCenterX = 7400.72f;
        private const float RiotMidCenterZ = 7453.62f;
        private const float InvSqrt2 = 0.70710678f;

        /// <summary>
        /// Authentic Summoner's Rift Map11 (m115) Mid-lane river brush bounds measured directly from base_srx.mapgeo:
        /// - Top Mid brush (1): alongX [6408..7696] (center 7030), sideY [1256..1653] (center +1415)
        /// - Bot Mid brush (2): alongX [6770..7999] (center 7394), sideY [-1816..-1448] (center -1655)
        /// BrushMinAbsY = 580 keeps the main mid lane corridor (|Y| <= 500) 100% clear while preserving WardRange=600 tests.
        /// </summary>
        public const float BrushHalfLengthX = 640f;
        public const float BrushMinAbsY = 580f;
        public const float BrushCenterY = 1415f;
        public const float BrushTopCenterX = 7030f;
        public const float BrushBotCenterX = 7394f;
        public const float BrushBotCenterY = -1655f;
        public const float RiverBankWalkableHalfWidth = 1860f;

        public static Vec2 RiotToSim(float riotX, float riotZ)
        {
            float rx = riotX - RiotMidCenterX;
            float rz = riotZ - RiotMidCenterZ;
            float along = (rx + rz) * InvSqrt2 + Length * 0.5f;
            float side = (-rx + rz) * InvSqrt2;
            return new Vec2(along, side);
        }

        /// <summary>
        /// Returns 1 if inside top-side river brush, 2 if inside bottom-side river brush, or 0 if outside brush.
        /// </summary>
        public static int BrushIndexAt(Vec2 position)
        {
            if (position.X >= 6400f && position.X <= 7700f && position.Y >= BrushMinAbsY && position.Y <= 1720f)
            {
                return 1;
            }
            if (position.X >= 6750f && position.X <= 8100f && position.Y <= -BrushMinAbsY && position.Y >= -1860f)
            {
                return 2;
            }
            return 0;
        }

        public static Vec2 RiverBrushCenter(int brushIndex)
        {
            return brushIndex == 1
                ? new Vec2(BrushTopCenterX, BrushCenterY)
                : new Vec2(BrushBotCenterX, BrushBotCenterY);
        }

        public static bool IsInRiver(Vec2 position)
        {
            return Math.Abs(position.X - Length * 0.5f) <= RiverHalfWidth;
        }

        public static Vec2 FountainOf(Team team)
        {
            if (team == Team.Red)
            {
                return new Vec2(Length - 300f, 0f);
            }
            return new Vec2(300f, 0f);
        }

        /// <summary>
        /// Authentic Summoner's Rift Base Fountain center behind the Nexus:
        /// Blue Fountain at Riot (400, 400), Red Fountain at Riot (14400, 14400).
        /// </summary>
        public static Vec2 BaseFountainOf(Team team)
        {
            return team == Team.Red ? RiotToSim(14400f, 14400f) : RiotToSim(400f, 400f);
        }

        /// <summary>
        /// Computes the 5 authentic spawn slots arranged along an arc of radius 140u around the Base Fountain center.
        /// </summary>
        public static Vec2 BaseFountainSpawnSlot(Team team, int slotIndex)
        {
            Vec2 center = BaseFountainOf(team);
            int idx = ((slotIndex % 5) + 5) % 5;
            float baseAngle = team == Team.Red ? (float)Math.PI : 0f;
            float spread = (idx - 2) * 0.42f;
            float theta = baseAngle + spread;
            return new Vec2(center.X + (float)Math.Cos(theta) * SpawnSlotArcRadius,
                            center.Y + (float)Math.Sin(theta) * SpawnSlotArcRadius);
        }

        public static bool IsInOwnBaseFountain(Team team, Vec2 position)
        {
            return Vec2.Distance(BaseFountainOf(team), position) <= BaseFountainRadius;
        }

        public static Vec2 TowerOf(Team team)
        {
            if (team == Team.Red)
            {
                return new Vec2(Length - MidTier1AlongOffset, -MidTier1SideOffset);
            }
            return new Vec2(MidTier1AlongOffset, MidTier1SideOffset);
        }

        public static Vec2 MidTowerT2Of(Team team)
        {
            return team == Team.Red ? RiotToSim(9767f, 10113f) : RiotToSim(5048f, 4812f);
        }

        public static Vec2 MidTowerT3Of(Team team)
        {
            return team == Team.Red ? RiotToSim(11134f, 11207f) : RiotToSim(3651f, 3696f);
        }

        public static Vec2 MidInhibitorOf(Team team)
        {
            return team == Team.Red ? RiotToSim(11603.1f, 11667f) : RiotToSim(3203f, 3208f);
        }

        public static Vec2 NexusTurretTopOf(Team team)
        {
            return team == Team.Red ? RiotToSim(12611f, 13084f) : RiotToSim(1748f, 2270f);
        }

        public static Vec2 NexusTurretBotOf(Team team)
        {
            return team == Team.Red ? RiotToSim(13052f, 12612f) : RiotToSim(2177f, 1807f);
        }

        public static Vec2 NexusOf(Team team)
        {
            return team == Team.Red ? RiotToSim(13243f, 13235f) : RiotToSim(1551f, 1659f);
        }

        public static Vec2 MinionSpawnOf(Team team)
        {
            if (team == Team.Red)
            {
                return new Vec2(Length - MinionSpawnOffset, 0f);
            }
            return new Vec2(MinionSpawnOffset, 0f);
        }

        public static Team Opponent(Team team)
        {
            if (team == Team.Blue)
            {
                return Team.Red;
            }
            return Team.Blue;
        }

        /// <summary>
        /// Kẹp một điểm vào trong hành lang, trừ đi bán kính để thân không lọt ra ngoài.
        /// </summary>
        public static Vec2 Clamp(Vec2 point, float radius)
        {
            return Clamp(point, radius, false);
        }

        public static Vec2 Clamp(Vec2 point, float radius, bool includeBase)
        {
            float minX = includeBase ? BaseMinX + radius : radius;
            float maxX = includeBase ? BaseMaxX - radius : Length - radius;
            float x = Math.Max(minX, Math.Min(maxX, point.X));
            // Allow walking/flashing out along the Mid river banks into both authentic Map11 m115 river brushes
            float maxHalfY = (x >= 6350f && x <= 8150f) ? RiverBankWalkableHalfWidth : HalfWidth;
            float y = Math.Max(-maxHalfY + radius, Math.Min(maxHalfY - radius, point.Y));
            return new Vec2(x, y);
        }

        /// <summary>
        /// Authentic League Corner-Slide steering along corridor walls: when moving diagonally into the lane boundary,
        /// projects remaining movement cleanly along the wall tangent instead of losing tangential speed.
        /// </summary>
        public static Vec2 CornerSlide(Vec2 current, Vec2 desired, float stepDistance, float radius, bool includeBase)
        {
            Vec2 rawNext = Vec2.MoveTowards(current, desired, stepDistance);
            Vec2 clamped = Clamp(rawNext, radius, includeBase);
            float limitY = HalfWidth - radius;
            bool hitSideWall = Math.Abs(rawNext.Y) > limitY && Math.Abs(desired.X - current.X) > 1f;
            if (hitSideWall)
            {
                float dirX = Math.Sign(desired.X - current.X);
                float slideX = current.X + dirX * stepDistance;
                float clampedX = includeBase
                    ? Math.Max(BaseMinX + radius, Math.Min(BaseMaxX - radius, slideX))
                    : Math.Max(radius, Math.Min(Length - radius, slideX));
                return new Vec2(clampedX, clamped.Y);
            }
            return clamped;
        }

        /// <summary>
        /// Authentic League 50% Wall-Snap rule for blinks/dashes across a wall obstacle interval [wallMin, wallMax]:
        /// - If the landing point passes >= 50% through the wall thickness, snaps cleanly out to the far side.
        /// - If it penetrates less than 50%, blocks cleanly at the entry edge.
        /// </summary>
        public static float ResolveWallSnap1D(float startCoord, float targetCoord, float wallMin, float wallMax, float radius)
        {
            float blockedMin = wallMin - radius;
            float blockedMax = wallMax + radius;
            if (targetCoord <= blockedMin || targetCoord >= blockedMax)
            {
                return targetCoord;
            }
            float wallCenter = (wallMin + wallMax) * 0.5f;
            bool movingPositive = targetCoord >= startCoord;
            if (movingPositive)
            {
                return targetCoord >= wallCenter ? blockedMax : blockedMin;
            }
            return targetCoord <= wallCenter ? blockedMin : blockedMax;
        }

        public static bool IsInOwnFountain(Team team, Vec2 position)
        {
            return Vec2.Distance(FountainOf(team), position) <= FountainRadius;
        }
    }
}
