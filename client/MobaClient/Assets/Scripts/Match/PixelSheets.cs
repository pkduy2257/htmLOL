using System;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Tờ khung nhiều hướng của một tướng, kết xuất từ mô hình 3D trong Blender (tools/blender): <see cref="Frames"/>[hướng][khung]. Hướng 0 quay mặt
    /// về camera, mỗi bậc 45 độ theo chiều kim đồng hồ trên màn hình (1 chếch phải gần, 2 sang phải, 3 chếch phải xa, 4 quay lưng, 5 chếch trái xa,
    /// 6 sang trái, 7 chếch trái gần). Các khung của một hướng xếp theo thứ tự đứng, đi, đánh, dùng chiêu; mọi khung cùng cỡ.
    /// </summary>
    public sealed class DirectionalSheet
    {
        public Texture2D[][] Frames;
        public int Directions;
        public int IdleCount;
        public int WalkCount;
        public int AttackCount;
        public int CastCount;

        /// <summary>Số điểm ảnh từ hàng đáy khung lên điểm chân của mô hình (gốc toạ độ khi kết xuất).</summary>
        public int Pivot;

        public int WalkStart
        {
            get { return IdleCount; }
        }

        public int AttackStart
        {
            get { return IdleCount + WalkCount; }
        }

        public int CastStart
        {
            get { return IdleCount + WalkCount + AttackCount; }
        }
    }

    /// <summary>
    /// Nạp tờ khung nhiều hướng từ Resources/PixelArt: &lt;tên&gt;_sheet.bytes (PNG, mỗi hàng một hướng, mỗi cột một khung) và &lt;tên&gt;_sheetinfo.json
    /// (cỡ ô, pivot, số hướng, số khung mỗi loại) do tools/blender/build_world.py ghi. Cắt thành từng texture riêng một lần khi nạp.
    /// </summary>
    public static class PixelSheets
    {
        [Serializable]
        private sealed class SheetInfo
        {
            public int cellW;
            public int cellH;
            public int pivot;
            public int directions;
            public int idle;
            public int walk;
            public int attack;
            public int cast;
        }

        /// <summary>
        /// Thông số một sprite đơn: pivot (điểm ảnh từ hàng đáy lên chân) và, nếu có, điểm đạn bay ra tính bằng điểm ảnh so với chân
        /// (shotX sang phải, shotY lên trên; shotY bằng 0 nghĩa là không có).
        /// </summary>
        [Serializable]
        public sealed class SpriteInfo
        {
            public int pivot;
            public int shotX;
            public int shotY;
        }

        /// <summary>Nạp tờ khung; thiếu tệp thì trả về null để nơi gọi dùng tranh cũ.</summary>
        public static DirectionalSheet Load(string name)
        {
            Texture2D sheetTexture = PixelArt.Get(name + "_sheet");
            TextAsset infoAsset = Resources.Load<TextAsset>("PixelArt/" + name + "_sheetinfo");
            if (sheetTexture == null || infoAsset == null)
            {
                return null;
            }
            SheetInfo info = JsonUtility.FromJson<SheetInfo>(infoAsset.text);
            if (info == null || info.cellW <= 0 || info.cellH <= 0 || info.directions <= 0)
            {
                return null;
            }

            int columns = info.idle + info.walk + info.attack + info.cast;
            Color32[] pixels = sheetTexture.GetPixels32();
            int sheetWidth = sheetTexture.width;
            int sheetHeight = sheetTexture.height;
            if (sheetWidth < columns * info.cellW || sheetHeight < info.directions * info.cellH)
            {
                Debug.LogWarning("Tờ khung " + name + " nhỏ hơn thông số ghi trong tệp thông số.");
                return null;
            }

            DirectionalSheet sheet = new DirectionalSheet();
            sheet.Directions = info.directions;
            sheet.IdleCount = info.idle;
            sheet.WalkCount = info.walk;
            sheet.AttackCount = info.attack;
            sheet.CastCount = info.cast;
            sheet.Pivot = info.pivot;
            sheet.Frames = new Texture2D[info.directions][];
            for (int direction = 0; direction < info.directions; direction++)
            {
                sheet.Frames[direction] = new Texture2D[columns];
                // Hàng của hướng tính từ đỉnh ảnh; texture Unity đánh số hàng từ đáy lên.
                int bottomRow = sheetHeight - (direction + 1) * info.cellH;
                for (int column = 0; column < columns; column++)
                {
                    Color32[] cell = new Color32[info.cellW * info.cellH];
                    int left = column * info.cellW;
                    for (int y = 0; y < info.cellH; y++)
                    {
                        Array.Copy(pixels, (bottomRow + y) * sheetWidth + left, cell, y * info.cellW, info.cellW);
                    }
                    Texture2D texture = new Texture2D(info.cellW, info.cellH, TextureFormat.RGBA32, false);
                    texture.name = name + "_d" + direction + "_" + column;
                    texture.SetPixels32(cell);
                    texture.Apply(false, false);
                    texture.filterMode = FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    sheet.Frames[direction][column] = texture;
                }
            }
            return sheet;
        }

        /// <summary>Đọc thông số một sprite đơn từ tệp (ví dụ tower_info.json); thiếu tệp thì trả về thông số rỗng (mọi giá trị 0).</summary>
        public static SpriteInfo LoadInfo(string infoName)
        {
            TextAsset asset = Resources.Load<TextAsset>("PixelArt/" + infoName);
            if (asset == null)
            {
                return new SpriteInfo();
            }
            SpriteInfo info = JsonUtility.FromJson<SpriteInfo>(asset.text);
            if (info == null)
            {
                return new SpriteInfo();
            }
            return info;
        }
    }
}
