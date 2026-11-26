using System.Collections.Generic;
using Moba.Protocol;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Giữ vài gói trạng thái gần nhất và nội suy vị trí giữa hai nhịp, để tướng di chuyển mượt dù server chỉ gửi
    /// 30 lần mỗi giây và mạng có thể đến lệch nhịp. Hiển thị trễ khoảng 3 nhịp (100 ms) so với gói mới nhất.
    /// </summary>
    public sealed class SnapshotBuffer
    {
        private const int Capacity = 20;
        private const float DelayTicks = 3f;
        private const float MaxLagTicks = 8f;

        private readonly List<MatchSnapshotMessage> snapshots = new List<MatchSnapshotMessage>();
        private float renderTick = -1f;

        public MatchSnapshotMessage Latest
        {
            get
            {
                if (snapshots.Count == 0)
                {
                    return null;
                }
                return snapshots[snapshots.Count - 1];
            }
        }

        public void Add(MatchSnapshotMessage snapshot)
        {
            if (Latest != null && snapshot.Tick <= Latest.Tick)
            {
                return;
            }
            snapshots.Add(snapshot);
            if (snapshots.Count > Capacity)
            {
                snapshots.RemoveAt(0);
            }
        }

        /// <summary>
        /// Tiến đồng hồ hiển thị theo thời gian khung hình. Bị tụt quá xa (tab bị ẩn, mạng giật) thì nhảy lên cho kịp.
        /// </summary>
        public void Advance(float deltaSeconds, int ticksPerSecond)
        {
            if (Latest == null)
            {
                return;
            }

            float target = Latest.Tick - DelayTicks;
            if (renderTick < 0f || target - renderTick > MaxLagTicks)
            {
                renderTick = target;
                return;
            }

            renderTick += deltaSeconds * ticksPerSecond;
            if (renderTick > Latest.Tick)
            {
                renderTick = Latest.Tick;
            }
        }

        /// <summary>
        /// Vị trí nội suy của một đơn vị tại nhịp đang hiển thị. Trả false nếu chưa có đủ dữ liệu.
        /// </summary>
        public bool TryInterpolate(int unitId, out Vector2 position, out float facing)
        {
            position = Vector2.zero;
            facing = 0f;

            MatchSnapshotMessage before = null;
            MatchSnapshotMessage after = null;
            foreach (MatchSnapshotMessage snapshot in snapshots)
            {
                if (snapshot.Tick <= renderTick)
                {
                    before = snapshot;
                }
                else if (after == null)
                {
                    after = snapshot;
                }
            }

            UnitSnapshot from = FindUnit(before, unitId);
            UnitSnapshot to = FindUnit(after, unitId);
            if (from == null && to == null)
            {
                return false;
            }
            if (from == null)
            {
                position = new Vector2(to.X, to.Y);
                facing = to.Facing;
                return true;
            }
            if (to == null)
            {
                position = new Vector2(from.X, from.Y);
                facing = from.Facing;
                return true;
            }

            float span = after.Tick - before.Tick;
            float t = Mathf.Clamp01((renderTick - before.Tick) / span);
            position = Vector2.Lerp(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y), t);
            facing = Mathf.LerpAngle(from.Facing * Mathf.Rad2Deg, to.Facing * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            return true;
        }

        private static UnitSnapshot FindUnit(MatchSnapshotMessage snapshot, int unitId)
        {
            if (snapshot == null)
            {
                return null;
            }
            foreach (UnitSnapshot unit in snapshot.Units)
            {
                if (unit.Id == unitId)
                {
                    return unit;
                }
            }
            return null;
        }
    }
}
