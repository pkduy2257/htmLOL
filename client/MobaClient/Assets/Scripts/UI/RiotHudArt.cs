using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Loads and caches authentic League of Legends HUD art slices extracted from Riot's UI.wad.client
    /// (clarity_hudatlas, statspanel_atlas, scoreboardatlas, minimap icons) stored under Resources/UI/RiotHud/.
    /// </summary>
    public static class RiotHudArt
    {
        private const string Folder = "UI/RiotHud/";
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            Texture2D tex;
            if (cache.TryGetValue(name, out tex) && tex != null)
            {
                return tex;
            }
            TextAsset asset = Resources.Load<TextAsset>(Folder + name);
            if (asset == null)
            {
                return null;
            }
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.name = name;
            if (!ImageConversion.LoadImage(tex, asset.bytes, false))
            {
                Object.Destroy(tex);
                return null;
            }
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            cache[name] = tex;
            return tex;
        }

        public static void Apply(VisualElement element, string name, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (element == null)
            {
                return;
            }
            Texture2D tex = Get(name);
            if (tex == null)
            {
                return;
            }
            element.style.backgroundImage = new StyleBackground(tex);
            element.style.unityBackgroundScaleMode = mode;
        }
    }
}
