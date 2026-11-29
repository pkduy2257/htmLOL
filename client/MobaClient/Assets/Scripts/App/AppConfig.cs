using System;
using UnityEngine;

namespace Moba.Client.App
{
    /// <summary>
    /// Địa chỉ server. Bản web đọc tham số "server" trên URL trang (ví dụ ?server=http://localhost:5080),
    /// không có thì mặc định server dev trên máy. Bản chạy thật sẽ đặt server cùng tên miền với trang.
    /// </summary>
    public static class AppConfig
    {
        public const string DefaultServerUrl = "http://localhost:5080";

        public static string ServerUrl()
        {
            string fromPage = ReadQueryParameter("server");
            if (!string.IsNullOrEmpty(fromPage))
            {
                return fromPage.TrimEnd('/');
            }

            string pageUrl = Application.absoluteURL;
            if (!string.IsNullOrEmpty(pageUrl) && Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri uri))
            {
                bool isHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
                if (isHttp)
                {
                    // Keep split dev static server (localhost:8080 -> localhost:5080) compatible with dev.ps1 up/smoke.
                    bool isSplitDevStatic = uri.Port == 8080
                        && (string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase));
                    if (!isSplitDevStatic)
                    {
                        return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
                    }
                }
            }

            return DefaultServerUrl;
        }

        /// <summary>
        /// Đổi http thành ws, https thành wss.
        /// </summary>
        public static string SocketUrl(string serverUrl)
        {
            if (serverUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return "wss://" + serverUrl.Substring("https://".Length);
            }
            if (serverUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                return "ws://" + serverUrl.Substring("http://".Length);
            }
            return serverUrl;
        }

        /// <summary>
        /// Bật cầu nối cho smoke test khi trang mở với ?test=1.
        /// </summary>
        public static bool TestHooksEnabled()
        {
            return ReadQueryParameter("test") == "1";
        }

        /// <summary>
        /// Biểu tượng đồ, ngọc, chiêu và chân dung dùng ảnh gốc của Riot; mở trang với ?icons=pixel để dùng bộ pixel 16 x 16.
        /// </summary>
        public static bool UseOriginalIcons()
        {
            return ReadQueryParameter("icons") != "pixel";
        }

        /// <summary>Tắt toàn bộ âm thanh khi trang mở với ?mute=1.</summary>
        public static bool SoundMuted()
        {
            return ReadQueryParameter("mute") == "1";
        }

        /// <summary>Giá trị một tham số trên địa chỉ trang (rỗng nếu không có); dùng cho các tham số thử nghe như ?flash=7.</summary>
        public static string QueryValue(string name)
        {
            string value = ReadQueryParameter(name);
            if (value == null)
            {
                return string.Empty;
            }
            return value;
        }

        private static string ReadQueryParameter(string name)
        {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }

            int queryStart = url.IndexOf('?');
            if (queryStart < 0)
            {
                return null;
            }

            string query = url.Substring(queryStart + 1);
            int hashStart = query.IndexOf('#');
            if (hashStart >= 0)
            {
                query = query.Substring(0, hashStart);
            }

            string[] pairs = query.Split('&');
            foreach (string pair in pairs)
            {
                int equals = pair.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }
                string key = pair.Substring(0, equals);
                if (key == name)
                {
                    return Uri.UnescapeDataString(pair.Substring(equals + 1));
                }
            }
            return null;
        }
    }
}
