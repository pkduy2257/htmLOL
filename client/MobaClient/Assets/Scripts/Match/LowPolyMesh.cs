using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Bộ ghép lưới low-poly tô màu theo đỉnh: mỗi tam giác có đỉnh riêng nên mặt phẳng đổ bóng rõ từng mặt
    /// (kiểu đa giác phẳng). Các khối (lăng trụ, hộp, khối cầu đa diện, vành khuyên) được đặt bằng ma trận rồi gộp
    /// thành một lưới, nên cả bản đồ chỉ tốn vài lần vẽ. Chiều mặt tam giác được tự sửa để luôn quay ra ngoài.
    /// </summary>
    public sealed class LowPolyMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public int VertexCount
        {
            get { return vertices.Count; }
        }

        /// <summary>
        /// Thêm một tam giác đã ở không gian của lưới; outwardHint là một điểm nằm phía trong khối,
        /// tam giác bị lật nếu mặt trước đang quay vào điểm đó.
        /// </summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 insidePoint, Color color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }
            Vector3 centroid = (a + b + c) / 3f;
            if (Vector3.Dot(normal, centroid - insidePoint) < 0f)
            {
                Vector3 swap = b;
                b = c;
                c = swap;
                normal = -normal;
            }
            AddTriangle(a, b, c, normal.normalized, color);
        }

        /// <summary>Tam giác của mặt đất: luôn quay mặt lên trên.</summary>
        public void GroundTriangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.y < 0f)
            {
                Vector3 swap = b;
                b = c;
                c = swap;
                normal = -normal;
            }
            AddTriangle(a, b, c, normal.normalized, color);
        }

        /// <summary>
        /// Mặt đất dạng lưới điểm dùng chung đỉnh: pháp tuyến lấy trung bình quanh mỗi điểm và màu nội suy mượt giữa các điểm,
        /// nên bề mặt mịn như tranh vẽ thay vì lộ từng tam giác phẳng. points[i, j] có i chạy theo X, j chạy theo Z.
        /// </summary>
        public void SmoothGrid(Vector3[,] points, Color[,] pointColors)
        {
            int columns = points.GetLength(0);
            int rows = points.GetLength(1);
            int start = vertices.Count;
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < rows; j++)
                {
                    Vector3 west = points[Mathf.Max(i - 1, 0), j];
                    Vector3 east = points[Mathf.Min(i + 1, columns - 1), j];
                    Vector3 south = points[i, Mathf.Max(j - 1, 0)];
                    Vector3 north = points[i, Mathf.Min(j + 1, rows - 1)];
                    Vector3 normal = Vector3.Cross(north - south, east - west);
                    if (normal.y < 0f)
                    {
                        normal = -normal;
                    }
                    vertices.Add(points[i, j]);
                    normals.Add(normal.normalized);
                    colors.Add(pointColors[i, j].linear);
                }
            }
            for (int i = 0; i < columns - 1; i++)
            {
                for (int j = 0; j < rows - 1; j++)
                {
                    int a = start + i * rows + j;
                    int b = start + (i + 1) * rows + j;
                    int c = start + (i + 1) * rows + (j + 1);
                    int d = start + i * rows + (j + 1);
                    // Đổi hướng đường chéo xen kẽ để mặt đất không lộ vân sọc.
                    if ((i + j) % 2 == 0)
                    {
                        AddUpwardTriangle(a, b, c);
                        AddUpwardTriangle(a, c, d);
                    }
                    else
                    {
                        AddUpwardTriangle(a, b, d);
                        AddUpwardTriangle(b, c, d);
                    }
                }
            }
        }

        private void AddUpwardTriangle(int a, int b, int c)
        {
            Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (normal.y < 0f)
            {
                int swap = b;
                b = c;
                c = swap;
            }
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>
        /// Lăng trụ đều (hoặc chóp cụt khi hai bán kính khác nhau) dựng đứng theo trục Y từ 0 tới height,
        /// rồi đặt bằng ma trận placement. topRadius bằng 0 thành hình chóp.
        /// </summary>
        public void Prism(Matrix4x4 placement, int sides, float bottomRadius, float topRadius, float height, Color color)
        {
            Vector3 inside = placement.MultiplyPoint3x4(new Vector3(0f, height * 0.5f, 0f));
            Vector3 bottomCenter = placement.MultiplyPoint3x4(Vector3.zero);
            Vector3 topCenter = placement.MultiplyPoint3x4(new Vector3(0f, height, 0f));
            for (int i = 0; i < sides; i++)
            {
                float angleA = (Mathf.PI * 2f * i) / sides;
                float angleB = (Mathf.PI * 2f * (i + 1)) / sides;
                Vector3 bottomA = placement.MultiplyPoint3x4(new Vector3(Mathf.Cos(angleA) * bottomRadius, 0f, Mathf.Sin(angleA) * bottomRadius));
                Vector3 bottomB = placement.MultiplyPoint3x4(new Vector3(Mathf.Cos(angleB) * bottomRadius, 0f, Mathf.Sin(angleB) * bottomRadius));
                Vector3 topA = placement.MultiplyPoint3x4(new Vector3(Mathf.Cos(angleA) * topRadius, height, Mathf.Sin(angleA) * topRadius));
                Vector3 topB = placement.MultiplyPoint3x4(new Vector3(Mathf.Cos(angleB) * topRadius, height, Mathf.Sin(angleB) * topRadius));

                Triangle(bottomA, bottomB, topB, inside, color);
                if (topRadius > 0f)
                {
                    Triangle(bottomA, topB, topA, inside, color);
                    Triangle(topCenter, topA, topB, inside, color);
                }
                Triangle(bottomCenter, bottomB, bottomA, inside, color);
            }
        }

        /// <summary>Hộp có tâm ở gốc tọa độ, kích thước size, đặt bằng ma trận placement.</summary>
        public void Box(Matrix4x4 placement, Vector3 size, Color color)
        {
            Vector3 half = size * 0.5f;
            Vector3[] corners = new Vector3[8];
            int index = 0;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        corners[index] = placement.MultiplyPoint3x4(new Vector3(half.x * x, half.y * y, half.z * z));
                        index++;
                    }
                }
            }
            Vector3 inside = placement.MultiplyPoint3x4(Vector3.zero);
            // Thứ tự góc: chỉ số = (x? 4) + (y? 2) + (z? 1), với 1 là phía dương.
            Face(corners[0], corners[1], corners[3], corners[2], inside, color);
            Face(corners[4], corners[5], corners[7], corners[6], inside, color);
            Face(corners[0], corners[1], corners[5], corners[4], inside, color);
            Face(corners[2], corners[3], corners[7], corners[6], inside, color);
            Face(corners[0], corners[2], corners[6], corners[4], inside, color);
            Face(corners[1], corners[3], corners[7], corners[5], inside, color);
        }

        /// <summary>
        /// Khối đa diện gần tròn (khối hai mươi mặt, chia nhỏ thêm subdivisions lần), bán kính 1 rồi đặt bằng ma trận.
        /// jitter khác 0 làm méo ngẫu nhiên các đỉnh để thành tảng đá hay tán cây không đều; seed giữ hình giống nhau mỗi lần dựng.
        /// </summary>
        public void Blob(Matrix4x4 placement, int subdivisions, float jitter, int seed, Color color)
        {
            List<Vector3> points = new List<Vector3>();
            List<int> faces = new List<int>();
            BuildIcosahedron(points, faces);
            for (int level = 0; level < subdivisions; level++)
            {
                Subdivide(points, faces);
            }

            System.Random random = new System.Random(seed);
            List<Vector3> placed = new List<Vector3>();
            foreach (Vector3 point in points)
            {
                float scale = 1f + ((float)random.NextDouble() * 2f - 1f) * jitter;
                placed.Add(placement.MultiplyPoint3x4(point.normalized * scale));
            }
            Vector3 inside = placement.MultiplyPoint3x4(Vector3.zero);
            for (int i = 0; i < faces.Count; i += 3)
            {
                Triangle(placed[faces[i]], placed[faces[i + 1]], placed[faces[i + 2]], inside, color);
            }
        }

        /// <summary>Vành khuyên nằm ngang (vòng dưới chân đơn vị, vòng ký hiệu quanh bệ đá).</summary>
        public void Ring(float innerRadius, float outerRadius, int segments, float y, Color color)
        {
            for (int i = 0; i < segments; i++)
            {
                float angleA = (Mathf.PI * 2f * i) / segments;
                float angleB = (Mathf.PI * 2f * (i + 1)) / segments;
                Vector3 innerA = new Vector3(Mathf.Cos(angleA) * innerRadius, y, Mathf.Sin(angleA) * innerRadius);
                Vector3 innerB = new Vector3(Mathf.Cos(angleB) * innerRadius, y, Mathf.Sin(angleB) * innerRadius);
                Vector3 outerA = new Vector3(Mathf.Cos(angleA) * outerRadius, y, Mathf.Sin(angleA) * outerRadius);
                Vector3 outerB = new Vector3(Mathf.Cos(angleB) * outerRadius, y, Mathf.Sin(angleB) * outerRadius);
                GroundTriangle(innerA, outerA, outerB, color);
                GroundTriangle(innerA, outerB, innerB, color);
            }
        }

        public Mesh Build(string name)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Dựng một vật có lưới này với vật liệu Toon tô màu theo đỉnh.</summary>
        public GameObject BuildObject(string name, Transform parent, float emission)
        {
            GameObject target = new GameObject(name);
            target.transform.SetParent(parent, false);
            MeshFilter filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = Build(name);
            MeshRenderer renderer = target.AddComponent<MeshRenderer>();
            ToonMaterials.Paint(renderer, Color.white, emission, true);
            return target;
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color color)
        {
            Triangle(a, b, c, inside, color);
            Triangle(a, c, d, inside, color);
        }

        private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
        {
            // Dự án dùng không gian màu tuyến tính: màu đỉnh không được Unity tự đổi như màu của vật liệu.
            Color linear = color.linear;
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                normals.Add(normal);
                colors.Add(linear);
            }
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        private static void BuildIcosahedron(List<Vector3> points, List<int> faces)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            points.Add(new Vector3(-1f, t, 0f));
            points.Add(new Vector3(1f, t, 0f));
            points.Add(new Vector3(-1f, -t, 0f));
            points.Add(new Vector3(1f, -t, 0f));
            points.Add(new Vector3(0f, -1f, t));
            points.Add(new Vector3(0f, 1f, t));
            points.Add(new Vector3(0f, -1f, -t));
            points.Add(new Vector3(0f, 1f, -t));
            points.Add(new Vector3(t, 0f, -1f));
            points.Add(new Vector3(t, 0f, 1f));
            points.Add(new Vector3(-t, 0f, -1f));
            points.Add(new Vector3(-t, 0f, 1f));
            int[] indices = new int[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            foreach (int index in indices)
            {
                faces.Add(index);
            }
        }

        private static void Subdivide(List<Vector3> points, List<int> faces)
        {
            Dictionary<long, int> middles = new Dictionary<long, int>();
            List<int> next = new List<int>();
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i];
                int b = faces[i + 1];
                int c = faces[i + 2];
                int ab = Middle(points, middles, a, b);
                int bc = Middle(points, middles, b, c);
                int ca = Middle(points, middles, c, a);
                next.Add(a); next.Add(ab); next.Add(ca);
                next.Add(b); next.Add(bc); next.Add(ab);
                next.Add(c); next.Add(ca); next.Add(bc);
                next.Add(ab); next.Add(bc); next.Add(ca);
            }
            faces.Clear();
            faces.AddRange(next);
        }

        private static int Middle(List<Vector3> points, Dictionary<long, int> middles, int a, int b)
        {
            int low = Mathf.Min(a, b);
            int high = Mathf.Max(a, b);
            long key = ((long)low << 32) + high;
            int found;
            if (middles.TryGetValue(key, out found))
            {
                return found;
            }
            Vector3 middle = ((points[a] + points[b]) * 0.5f).normalized * points[a].magnitude;
            points.Add(middle);
            middles[key] = points.Count - 1;
            return points.Count - 1;
        }
    }
}
