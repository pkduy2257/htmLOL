using System;

namespace Moba.Client.Net
{
    /// <summary>
    /// Lỗi từ REST: mang mã trạng thái, mã lỗi của server (trường "code") và thông báo đọc được với người chơi.
    /// Mất mạng hoặc server tắt thì mã trạng thái là 0.
    /// </summary>
    public sealed class ApiException : Exception
    {
        public ApiException(long statusCode, string code, string message) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
        }

        public long StatusCode { get; }

        public string Code { get; }
    }
}
