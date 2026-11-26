using System.Collections.Generic;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Mô hình low-poly tự thiết kế cho lính, trụ và mắt, dựng bằng code, không phỏng theo game nào.
    /// Mỗi loại và mỗi phe chỉ dựng lưới một lần rồi dùng chung. Mặt trước của mô hình là trục +Z.
    /// Phần tự phát sáng (pha lê đỉnh trụ, quả cầu phép, mắt canh) là vật riêng để đổi độ sáng và xoay.
    /// </summary>
    public static class UnitModels
    {
        public sealed class Model
        {
            public Mesh Body;
            public Mesh Glow;
            public Vector3 GlowPosition;
            public Color GlowColor;
            public bool GlowSpins;
            public float HeadHeight;
        }

        private static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();

        private static readonly Color Stone = new Color(0.62f, 0.6f, 0.56f);
        private static readonly Color StoneDark = new Color(0.4f, 0.39f, 0.38f);
        private static readonly Color Metal = new Color(0.62f, 0.64f, 0.7f);
        private static readonly Color Leather = new Color(0.32f, 0.22f, 0.15f);
        private static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f);
        private static readonly Color Cloth = new Color(0.2f, 0.21f, 0.25f);

        public static Model Get(UnitKind kind, MinionType minionType, Team team, Color teamColor, float radiusMeters)
        {
            string key = kind + "/" + minionType + "/" + team + "/" + radiusMeters.ToString("0.00");
            Model model;
            if (cache.TryGetValue(key, out model))
            {
                return model;
            }

            if (kind == UnitKind.Tower)
            {
                model = BuildTower(teamColor, radiusMeters);
            }
            else if (kind == UnitKind.Ward)
            {
                model = BuildWard(teamColor);
            }
            else if (minionType == MinionType.Caster)
            {
                model = BuildCaster(teamColor, radiusMeters);
            }
            else if (minionType == MinionType.Cannon)
            {
                model = BuildCannon(teamColor, radiusMeters);
            }
            else
            {
                model = BuildMelee(teamColor, radiusMeters);
            }
            cache[key] = model;
            return model;
        }

        /// <summary>Vành khuyên dưới chân, màu trắng để tô màu phe và màu trạng thái bằng _BaseColor.</summary>
        public static Mesh SelectionRing()
        {
            Model model;
            if (cache.TryGetValue("ring", out model))
            {
                return model.Body;
            }
            LowPolyMesh mesh = new LowPolyMesh();
            mesh.Ring(0.82f, 1f, 32, 0f, Color.white);
            model = new Model();
            model.Body = mesh.Build("SelectionRing");
            cache["ring"] = model;
            return model.Body;
        }

        /// <summary>Lính cận chiến: mũ giáp có mào màu phe, giáp thân, khiên tròn tay trái, kiếm ngắn tay phải.</summary>
        private static Model BuildMelee(Color team, float radius)
        {
            float s = radius / 0.35f;
            Matrix4x4 scale = Matrix4x4.Scale(new Vector3(s, s, s));
            LowPolyMesh mesh = new LowPolyMesh();
            Color armor = Color.Lerp(team, Metal, 0.35f);

            mesh.Box(scale * Matrix4x4.Translate(new Vector3(-0.12f, 0.14f, 0f)), new Vector3(0.12f, 0.28f, 0.14f), Cloth);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0.12f, 0.14f, 0f)), new Vector3(0.12f, 0.28f, 0.14f), Cloth);
            mesh.Prism(scale * Matrix4x4.Translate(new Vector3(0f, 0.26f, 0f)), 6, 0.27f, 0.22f, 0.42f, armor);
            mesh.Prism(scale * Matrix4x4.Translate(new Vector3(0f, 0.3f, 0f)), 6, 0.285f, 0.285f, 0.07f, Leather);
            mesh.Blob(scale * Matrix4x4.TRS(new Vector3(0f, 0.86f, 0f), Quaternion.identity, new Vector3(0.18f, 0.17f, 0.19f)), 1, 0f, 1, Metal);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0f, 1.0f, -0.02f)), new Vector3(0.05f, 0.1f, 0.3f), team);
            mesh.Prism(scale * Matrix4x4.TRS(new Vector3(-0.3f, 0.5f, 0.02f), Quaternion.Euler(0f, 0f, 90f), Vector3.one), 8, 0.2f, 0.2f, 0.05f, team);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0.3f, 0.5f, 0.22f)), new Vector3(0.05f, 0.05f, 0.5f), Metal);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0.3f, 0.5f, -0.02f)), new Vector3(0.16f, 0.04f, 0.04f), Leather);

            Model model = new Model();
            model.Body = mesh.Build("MinionMelee");
            model.HeadHeight = 1.4f * s;
            return model;
        }

        /// <summary>Lính đánh xa: áo choàng hình chóp màu phe, mũ trùm, gậy gỗ cầm quả cầu phép phát sáng.</summary>
        private static Model BuildCaster(Color team, float radius)
        {
            float s = radius / 0.3f;
            Matrix4x4 scale = Matrix4x4.Scale(new Vector3(s, s, s));
            LowPolyMesh mesh = new LowPolyMesh();
            Color robe = Color.Lerp(team, Cloth, 0.35f);

            mesh.Prism(scale, 8, 0.3f, 0.12f, 0.72f, robe);
            mesh.Prism(scale * Matrix4x4.Translate(new Vector3(0f, 0.3f, 0f)), 8, 0.235f, 0.235f, 0.06f, Leather);
            mesh.Blob(scale * Matrix4x4.TRS(new Vector3(0f, 0.82f, -0.02f), Quaternion.identity, new Vector3(0.16f, 0.17f, 0.17f)), 1, 0f, 2, team);
            mesh.Prism(scale * Matrix4x4.Translate(new Vector3(0.24f, 0f, 0.08f)), 4, 0.03f, 0.025f, 1.0f, Wood);

            Model model = new Model();
            model.Body = mesh.Build("MinionCaster");
            model.Glow = GlowBlob(0.09f * s);
            model.GlowPosition = new Vector3(0.24f, 1.08f, 0.08f) * s;
            model.GlowColor = Color.Lerp(team, Color.white, 0.4f);
            model.HeadHeight = 1.35f * s;
            return model;
        }

        /// <summary>Xe pháo: thùng xe gỗ có viền màu phe, bốn bánh, nòng pháo kim loại hướng về phía trước.</summary>
        private static Model BuildCannon(Color team, float radius)
        {
            float s = radius / 0.5f;
            Matrix4x4 scale = Matrix4x4.Scale(new Vector3(s, s, s));
            LowPolyMesh mesh = new LowPolyMesh();

            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0f, 0.42f, 0f)), new Vector3(0.75f, 0.3f, 1.05f), Wood);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0f, 0.6f, 0f)), new Vector3(0.8f, 0.06f, 1.1f), team);
            float[] wheelX = new float[] { -0.42f, 0.42f };
            float[] wheelZ = new float[] { -0.33f, 0.33f };
            foreach (float x in wheelX)
            {
                foreach (float z in wheelZ)
                {
                    mesh.Prism(scale * Matrix4x4.TRS(new Vector3(x - 0.05f, 0.24f, z), Quaternion.Euler(0f, 0f, -90f), Vector3.one), 8, 0.22f, 0.22f, 0.1f, Leather);
                }
            }
            mesh.Prism(scale * Matrix4x4.TRS(new Vector3(0f, 0.8f, -0.25f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), 8, 0.15f, 0.12f, 0.85f, StoneDark);
            mesh.Prism(scale * Matrix4x4.TRS(new Vector3(0f, 0.8f, 0.55f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), 8, 0.16f, 0.16f, 0.08f, Metal);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0f, 0.95f, -0.48f)), new Vector3(0.04f, 0.5f, 0.04f), Wood);
            mesh.Box(scale * Matrix4x4.Translate(new Vector3(0.11f, 1.08f, -0.48f)), new Vector3(0.22f, 0.16f, 0.02f), team);

            Model model = new Model();
            model.Body = mesh.Build("MinionCannon");
            model.HeadHeight = 1.8f * s;
            return model;
        }

        /// <summary>
        /// Trụ: chân đá bát giác, thân thuôn có đai màu phe, sàn đỉnh với bốn mũi nhọn,
        /// trên cùng là pha lê màu phe phát sáng xoay chậm để nhìn xa vẫn biết trụ của ai.
        /// </summary>
        private static Model BuildTower(Color team, float radius)
        {
            float r = Mathf.Max(radius, 0.6f);
            LowPolyMesh mesh = new LowPolyMesh();

            mesh.Prism(Matrix4x4.identity, 8, r * 1.25f, r * 1.1f, 0.5f, StoneDark);
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 0.5f, 0f)), 8, r * 0.9f, r * 0.66f, 3.2f, Stone);
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 1.6f, 0f)), 8, r * 0.84f, r * 0.82f, 0.28f, team);
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 2.9f, 0f)), 8, r * 0.73f, r * 0.72f, 0.2f, team);
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 3.7f, 0f)), 8, r * 0.95f, r * 1.05f, 0.35f, StoneDark);
            for (int i = 0; i < 4; i++)
            {
                float angle = Mathf.PI * 0.25f + (Mathf.PI * 0.5f * i);
                Vector3 corner = new Vector3(Mathf.Cos(angle) * r * 0.85f, 4.05f, Mathf.Sin(angle) * r * 0.85f);
                mesh.Prism(Matrix4x4.Translate(corner), 4, r * 0.16f, 0f, 0.7f, Stone);
            }
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 4.05f, 0f)), 6, r * 0.35f, r * 0.2f, 0.45f, Metal);

            Model model = new Model();
            model.Body = mesh.Build("Tower");
            LowPolyMesh crystal = new LowPolyMesh();
            crystal.Prism(Matrix4x4.identity, 4, 0.42f, 0f, 0.7f, Color.white);
            crystal.Prism(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(180f, 0f, 0f), Vector3.one), 4, 0.42f, 0f, 0.55f, Color.white);
            model.Glow = crystal.Build("TowerCrystal");
            model.GlowPosition = new Vector3(0f, 5.2f, 0f);
            model.GlowColor = team;
            model.GlowSpins = true;
            model.HeadHeight = 5.9f;
            return model;
        }

        /// <summary>Mắt canh: cọc gỗ nhỏ, đỉnh là con mắt phát sáng màu phe.</summary>
        private static Model BuildWard(Color team)
        {
            LowPolyMesh mesh = new LowPolyMesh();
            mesh.Prism(Matrix4x4.identity, 5, 0.13f, 0.08f, 0.55f, Wood);
            mesh.Prism(Matrix4x4.Translate(new Vector3(0f, 0.5f, 0f)), 5, 0.16f, 0.16f, 0.06f, team);

            Model model = new Model();
            model.Body = mesh.Build("Ward");
            model.Glow = GlowBlob(0.12f);
            model.GlowPosition = new Vector3(0f, 0.72f, 0f);
            model.GlowColor = Color.Lerp(team, new Color(1f, 0.95f, 0.5f), 0.5f);
            model.GlowSpins = true;
            model.HeadHeight = 1.2f;
            return model;
        }

        private static Mesh GlowBlob(float radius)
        {
            LowPolyMesh mesh = new LowPolyMesh();
            mesh.Blob(Matrix4x4.Scale(new Vector3(radius, radius, radius)), 1, 0f, 3, Color.white);
            return mesh.Build("GlowBlob");
        }
    }
}
