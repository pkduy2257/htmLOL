using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Quy ước nhìn chung của cảnh pixel art, theo camera của game gốc: camera trực giao nghiêng 56 độ, cố định, không xoay theo phe
    /// (căn cứ xanh góc dưới trái, đỏ góc trên phải, đường giữa chạy chéo). Thế giới dựng ở 360 điểm ảnh cao rồi phóng lên bằng lọc điểm;
    /// một mét ngang trên màn hình bằng 20 điểm ảnh, một mét sâu bằng 20 nhân sin góc nghiêng (khoảng 16,6) điểm ảnh. Mọi sprite xoay mặt
    /// về camera, tranh mặt đất và vết dưới chân nằm phẳng trên sân. Vị trí được bám lưới điểm ảnh để hình không rung.
    /// </summary>
    public static class PixelView
    {
        public const float PixelsPerMeter = 20f;

        /// <summary>Số điểm ảnh theo chiều cao của cảnh 3D sau khi giảm độ phân giải.</summary>
        public const int InternalHeight = 360;

        /// <summary>Góc nghiêng của camera so với mặt đất: camera game gốc nhìn xuống khoảng 56 độ, mặt đất co dọc còn sin(56 độ) ~ 0,83.</summary>
        public const float PitchDegrees = 56f;

        /// <summary>Camera đặt lùi xa tiêu điểm chừng này mét (trực giao nên chỉ cần đủ xa để không cắt cảnh).</summary>
        public const float CameraDistance = 60f;

        /// <summary>Authentic League of Legends calibrated zoom distance (FOV 42 deg, pitch 56 deg, distance 22.5m).</summary>
        public const float PerspectiveFov = 42f;
        public const float PerspectiveDistance = 22.5f;

        /// <summary>Active camera distance driven by GameVisualConfig.json (fallback 22.5m).</summary>
        public static float ActivePerspectiveDistance
        {
            get
            {
                float cfgDist = GameConfigService.Current.worldScaleAndCamera.cameraDistanceMeters;
                return cfgDist > 4f ? Mathf.Clamp(cfgDist, 12f, 35f) : PerspectiveDistance;
            }
        }

        private static Quaternion cameraRotation = Quaternion.identity;
        private static Quaternion flatRotation = Quaternion.identity;
        private static Vector3 right = Vector3.right;
        private static Vector3 up = Vector3.up;
        private static Vector3 forward = Vector3.forward;

        /// <summary>Nửa chiều cao khung nhìn trực giao: 360 điểm ảnh chia 20 điểm ảnh mỗi mét chia 2.</summary>
        public static float OrthoSize
        {
            get { return InternalHeight / (2f * PixelsPerMeter); }
        }

        public static float SinPitch
        {
            get { return Mathf.Sin(PitchDegrees * Mathf.Deg2Rad); }
        }

        public static Quaternion CameraRotation
        {
            get { return cameraRotation; }
        }

        /// <summary>Xoay đặt tấm hình nằm phẳng trên sân, cạnh trên của hình hướng về phía xa của màn hình (trục Z dương).</summary>
        public static Quaternion FlatRotation
        {
            get { return flatRotation; }
        }

        public static Vector3 Right
        {
            get { return right; }
        }

        public static Vector3 Up
        {
            get { return up; }
        }

        /// <summary>Hướng nhìn của camera (xuống và về phía xa).</summary>
        public static Vector3 Forward
        {
            get { return forward; }
        }

        /// <summary>Đặt hướng nhìn cố định của cảnh pixel: camera nhìn về phía +Z, nghiêng xuống PitchDegrees.</summary>
        public static void Configure()
        {
            float pitch = PitchDegrees * Mathf.Deg2Rad;
            forward = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
            cameraRotation = Quaternion.LookRotation(forward, Vector3.up);
            right = cameraRotation * Vector3.right;
            up = cameraRotation * Vector3.up;
            flatRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        /// <summary>
        /// Chỉ số hướng nhìn (0 tới count - 1) của một vector hướng trên mặt đất theo màn hình: 0 quay mặt về camera, mỗi bậc 360 / count độ theo chiều
        /// kim đồng hồ trên màn hình (với 8 hướng: 1 chếch phải gần, 2 sang phải, 3 chếch phải xa, 4 quay lưng, 5 chếch trái xa, 6 sang trái,
        /// 7 chếch trái gần). Cùng quy ước với các tờ khung kết xuất từ Blender (tools/blender/pixlib.py, face_direction).
        /// </summary>
        public static int DirectionIndex(Vector3 groundDirection, int count)
        {
            Vector3 groundForward = new Vector3(0f, 0f, 1f);
            float toRight = Vector3.Dot(groundDirection, right);
            float towardViewer = -Vector3.Dot(groundDirection, groundForward);
            if (Mathf.Abs(toRight) < 0.0001f && Mathf.Abs(towardViewer) < 0.0001f)
            {
                return 0;
            }
            float angle = Mathf.Atan2(toRight, towardViewer) * Mathf.Rad2Deg;
            int index = Mathf.RoundToInt(angle / (360f / count));
            index = index % count;
            if (index < 0)
            {
                index += count;
            }
            return index;
        }

        /// <summary>
        /// Bám một điểm trong thế giới vào lưới điểm ảnh của màn hình (theo hai trục phải và lên của camera).
        /// Dùng cho sprite đứng, camera và mọi thứ có chiều cao.
        /// </summary>
        public static Vector3 Snap(Vector3 world)
        {
            float r = Vector3.Dot(world, right);
            float u = Vector3.Dot(world, up);
            float snappedRight = Mathf.Round(r * PixelsPerMeter) / PixelsPerMeter;
            float snappedUp = Mathf.Round(u * PixelsPerMeter) / PixelsPerMeter;
            return world + right * (snappedRight - r) + up * (snappedUp - u);
        }

        /// <summary>
        /// Bám một điểm trên mặt sân vào lưới điểm ảnh của tranh nền: ngang theo X (20 điểm ảnh mỗi mét), dọc theo Z
        /// (20 nhân sin góc nghiêng điểm ảnh mỗi mét), vẫn giữ độ cao.
        /// </summary>
        public static Vector3 SnapFlat(Vector3 world)
        {
            float cellX = 1f / PixelsPerMeter;
            float cellZ = 1f / (PixelsPerMeter * SinPitch);
            return new Vector3(Mathf.Round(world.x / cellX) * cellX, world.y, Mathf.Round(world.z / cellZ) * cellZ);
        }
    }
}
