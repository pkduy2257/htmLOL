using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Tấm phẳng và vật liệu dùng chung cho mọi sprite pixel art: tấm gốc ở giữa đáy (nhân vật, cây), tấm gốc ở giữa (hiệu ứng, vết dưới chân)
    /// và vật liệu Moba/Sprite. Dựng một lần rồi dùng lại.
    /// </summary>
    public static class PixelQuads
    {
        private static Mesh bottom;
        private static Mesh center;
        private static Material material;
        private static Material additiveMaterial;
        private static Material groundMaterial;

        /// <summary>Tấm đơn vị gốc ở giữa cạnh dưới: đặt chân nhân vật trên mặt đất.</summary>
        public static Mesh Bottom
        {
            get
            {
                if (bottom == null)
                {
                    bottom = Build("PixelQuadBottom", 0f);
                }
                return bottom;
            }
        }

        /// <summary>Tấm đơn vị gốc ở tâm: hiệu ứng tỏa ra quanh một điểm.</summary>
        public static Mesh Center
        {
            get
            {
                if (center == null)
                {
                    center = Build("PixelQuadCenter", -0.5f);
                }
                return center;
            }
        }

        /// <summary>Vật liệu Moba/Sprite chung; từng sprite đặt texture và các thông số bằng MaterialPropertyBlock.</summary>
        public static Material SpriteMaterial
        {
            get
            {
                if (material == null)
                {
                    Shader shader = Resources.Load<Shader>("Shaders/MobaSprite");
                    if (shader == null || !shader.isSupported)
                    {
                        Debug.LogWarning("Không dùng được shader Moba/Sprite, tạm dùng Unlit của URP.");
                        shader = Shader.Find("Universal Render Pipeline/Unlit");
                    }
                    material = new Material(shader);
                    material.name = "MobaSprite";
                }
                return material;
            }
        }

        /// <summary>Vật liệu Moba/FxAdditive dùng cho hiệu ứng phép thuật phát sáng (Sóng Âm, Tường Gió, Đuốc lửa, Vòng năng lượng).</summary>
        public static Material AdditiveMaterial
        {
            get
            {
                if (additiveMaterial == null)
                {
                    Shader shader = Resources.Load<Shader>("Shaders/MobaFxAdditive");
                    if (shader == null || !shader.isSupported)
                    {
                        return SpriteMaterial;
                    }
                    additiveMaterial = new Material(shader);
                    additiveMaterial.name = "MobaFxAdditive";
                }
                return additiveMaterial;
            }
        }

        /// <summary>Vật liệu Moba/Ground (Opaque, ZWrite On, Fog mượt) dùng riêng cho tấm mặt đất Summoner's Rift.</summary>
        public static Material GroundMaterial
        {
            get
            {
                if (groundMaterial == null)
                {
                    Shader shader = Resources.Load<Shader>("Shaders/MobaGround");
                    if (shader == null || !shader.isSupported)
                    {
                        shader = Shader.Find("Universal Render Pipeline/Unlit");
                    }
                    groundMaterial = new Material(shader);
                    groundMaterial.name = "MobaGround";
                }
                return groundMaterial;
            }
        }

        private static Mesh Build(string name, float bottomY)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, bottomY, 0f), new Vector3(0.5f, bottomY, 0f),
                new Vector3(0.5f, bottomY + 1f, 0f), new Vector3(-0.5f, bottomY + 1f, 0f)
            };
            mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
