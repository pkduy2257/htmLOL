using System;
using System.Collections.Generic;
using System.IO;
using Moba.Client.Match;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Xuất ảnh xem trước các sprite hiệu ứng pixel art dựng bằng mã (<see cref="PixelFxSheets"/>) mà không cần dựng bản web: mỗi hàng là một
    /// hiệu ứng, các khung xếp ngang và phóng lớn trên nền cỏ; hàng cuối đặt lửa bám thân chồng lên hình Lee Sin để xem lửa che người ra sao.
    /// Chạy ngầm: Unity.exe -batchmode -quit -projectPath client/MobaClient -executeMethod Moba.Client.Editor.FxSheetPreview.Export -fxOut thư_mục
    /// </summary>
    public static class FxSheetPreview
    {
        private const int Zoom = 5;
        private const int Gap = 6;

        public static void Export()
        {
            string outDir = ReadArgument("-fxOut");
            if (string.IsNullOrEmpty(outDir))
            {
                Debug.LogError("Thiếu tham số -fxOut <thư mục>");
                return;
            }
            Directory.CreateDirectory(outDir);

            Color flashGold = new Color(1f, 0.96f, 0.7f);
            List<string> names = new List<string>();
            List<Texture2D[]> rows = new List<Texture2D[]>();
            names.Add("Burning 28x42");
            rows.Add(PixelFxSheets.Burning(28, 42));
            names.Add("Fireball");
            rows.Add(PixelFxSheets.Fireball());
            names.Add("Flare 6");
            rows.Add(PixelFxSheets.Flare(6, flashGold));
            names.Add("Flare 9");
            rows.Add(PixelFxSheets.Flare(9, flashGold));

            Color wind = new Color(0.78f, 0.95f, 1f);
            names.Add("WindColumn");
            rows.Add(PixelFxSheets.WindColumn(wind));
            names.Add("Wind wall x9 (khung 0, 2, 4)");
            rows.Add(WallRow(wind, new int[] { 0, 2, 4 }, 9));
            names.Add("Tornado");
            rows.Add(PixelFxSheets.Tornado(wind));
            names.Add("Cross xanh luc");
            rows.Add(PixelFxSheets.Cross(new Color(0.4f, 0.95f, 0.52f)));
            names.Add("Shuriken");
            rows.Add(PixelFxSheets.Shuriken(new Color(0.86f, 0.14f, 0.2f)));

            ChampionLook look = PixelSprites.Champion(ChampionId.LeeSin, Team.Blue);
            if (look != null)
            {
                Texture2D body = look.Frames[look.IdleStart];
                Texture2D[] burning = PixelFxSheets.Burning(28, 42);
                Texture2D[] onBody = new Texture2D[burning.Length];
                for (int index = 0; index < burning.Length; index++)
                {
                    onBody[index] = Overlay(body, burning[index]);
                }
                names.Add("Burning on Lee Sin");
                rows.Add(onBody);
            }

            ChampionId[] roster = new ChampionId[] { ChampionId.LeeSin, ChampionId.Yasuo, ChampionId.Zed };
            foreach (ChampionId champion in roster)
            {
                ChampionLook figure = PixelSprites.Champion(champion, Team.Blue);
                if (figure != null)
                {
                    names.Add(champion.ToString() + " frames");
                    rows.Add(figure.Frames);
                }
            }

            Texture2D sheet = Compose(rows);
            File.WriteAllBytes(Path.Combine(outDir, "fx-sheets.png"), sheet.EncodeToPNG());
            Debug.Log("Đã xuất " + rows.Count + " hàng sprite hiệu ứng vào " + outDir + " (" + string.Join(", ", names.ToArray()) + ")");
        }

        /// <summary>Một hàng mô phỏng Tường Gió: count cột gió đặt cạnh nhau cách 13 điểm ảnh (như cách 0,65 mét trong trận), mỗi ảnh lấy một khung của cột.</summary>
        private static Texture2D[] WallRow(Color color, int[] frameIndices, int count)
        {
            Texture2D[] column = PixelFxSheets.WindColumn(color);
            Texture2D[] result = new Texture2D[frameIndices.Length];
            for (int shown = 0; shown < frameIndices.Length; shown++)
            {
                int width = 13 * (count - 1) + column[0].width;
                int height = column[0].height;
                Texture2D wall = new Texture2D(width, height, TextureFormat.RGBA32, false);
                wall.filterMode = FilterMode.Point;
                Color32[] pixels = new Color32[width * height];
                for (int index = 0; index < count; index++)
                {
                    // Mỗi cột chạy nhanh chậm khác nhau trong trận nên ở đây lệch khung theo chỉ số cột.
                    Texture2D frame = column[(frameIndices[shown] + index % 3) % column.Length];
                    Blit(pixels, width, frame, index * 13, 0);
                }
                wall.SetPixels32(pixels);
                wall.Apply(false, false);
                result[shown] = wall;
            }
            return result;
        }

        /// <summary>Đặt sprite phủ lên thân, cùng gốc giữa đáy; điểm ảnh phủ có độ trong suốt khác 0 thì thay điểm ảnh thân.</summary>
        private static Texture2D Overlay(Texture2D body, Texture2D cover)
        {
            int width = Mathf.Max(body.width, cover.width);
            int height = Mathf.Max(body.height, cover.height);
            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Point;
            Color32[] pixels = new Color32[width * height];
            Blit(pixels, width, body, (width - body.width) / 2, 0);
            Blit(pixels, width, cover, (width - cover.width) / 2, 0);
            result.SetPixels32(pixels);
            result.Apply(false, false);
            return result;
        }

        private static void Blit(Color32[] target, int targetWidth, Texture2D source, int offsetX, int offsetY)
        {
            Color32[] pixels = source.GetPixels32();
            for (int y = 0; y < source.height; y++)
            {
                for (int x = 0; x < source.width; x++)
                {
                    Color32 pixel = pixels[y * source.width + x];
                    if (pixel.a != 0)
                    {
                        target[(y + offsetY) * targetWidth + x + offsetX] = pixel;
                    }
                }
            }
        }

        /// <summary>Xếp các hàng khung thành một ảnh: nền cỏ, khung phóng <see cref="Zoom"/> lần lọc điểm, gốc ở đáy mỗi ô.</summary>
        private static Texture2D Compose(List<Texture2D[]> rows)
        {
            int width = 0;
            int height = Gap;
            List<int> rowHeights = new List<int>();
            foreach (Texture2D[] row in rows)
            {
                int rowWidth = Gap;
                int rowHeight = 0;
                foreach (Texture2D frame in row)
                {
                    rowWidth += frame.width * Zoom + Gap;
                    rowHeight = Mathf.Max(rowHeight, frame.height * Zoom);
                }
                width = Mathf.Max(width, rowWidth);
                rowHeights.Add(rowHeight);
                height += rowHeight + Gap;
            }

            Color32 grass = new Color32(58, 98, 52, 255);
            Color32[] canvas = new Color32[width * height];
            for (int index = 0; index < canvas.Length; index++)
            {
                canvas[index] = grass;
            }

            int top = height - Gap;
            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                int baseY = top - rowHeights[rowIndex];
                int cursor = Gap;
                foreach (Texture2D frame in rows[rowIndex])
                {
                    Color32[] pixels = frame.GetPixels32();
                    for (int y = 0; y < frame.height; y++)
                    {
                        for (int x = 0; x < frame.width; x++)
                        {
                            Color32 pixel = pixels[y * frame.width + x];
                            if (pixel.a == 0)
                            {
                                continue;
                            }
                            for (int dy = 0; dy < Zoom; dy++)
                            {
                                for (int dx = 0; dx < Zoom; dx++)
                                {
                                    canvas[(baseY + y * Zoom + dy) * width + cursor + x * Zoom + dx] = pixel;
                                }
                            }
                        }
                    }
                    cursor += frame.width * Zoom + Gap;
                }
                top = baseY - Gap;
            }

            Texture2D sheet = new Texture2D(width, height, TextureFormat.RGBA32, false);
            sheet.SetPixels32(canvas);
            sheet.Apply(false, false);
            return sheet;
        }

        private static string ReadArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int index = 0; index < args.Length - 1; index++)
            {
                if (args[index] == name)
                {
                    return args[index + 1];
                }
            }
            return null;
        }
    }
}
