using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Moba.Server.Tests.Support;

/// <summary>
/// Gọi REST và đọc kết quả. Trạng thái không như mong đợi thì ném lỗi kèm nội dung phản hồi để dễ đọc khi test hỏng.
/// </summary>
public static class ApiClient
{
    public static async Task<T> PostAsync<T>(HttpClient client, string path, object? body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(path, body);
        return await ReadAsync<T>(response);
    }

    public static async Task<T> GetAsync<T>(HttpClient client, string path)
    {
        HttpResponseMessage response = await client.GetAsync(path);
        return await ReadAsync<T>(response);
    }

    /// <summary>
    /// Gửi yêu cầu mong đợi lỗi, trả mã trạng thái và trường "code" trong ProblemDetails.
    /// </summary>
    public static async Task<ApiError> PostExpectErrorAsync(HttpClient client, string path, object? body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(path, body);
        if (response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Mong đợi lỗi nhưng " + path + " trả " + (int)response.StatusCode + ".");
        }

        string text = await response.Content.ReadAsStringAsync();
        string code = string.Empty;
        if (text.Length > 0)
        {
            using JsonDocument document = JsonDocument.Parse(text);
            if (document.RootElement.TryGetProperty("code", out JsonElement codeElement))
            {
                code = codeElement.GetString() ?? string.Empty;
            }
        }
        return new ApiError { Status = response.StatusCode, Code = code };
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            string text = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException("Gọi API thất bại " + (int)response.StatusCode + ": " + text);
        }
        T? value = await response.Content.ReadFromJsonAsync<T>();
        if (value == null)
        {
            throw new InvalidOperationException("API trả nội dung rỗng.");
        }
        return value;
    }
}

public sealed class ApiError
{
    public HttpStatusCode Status { get; set; }

    public string Code { get; set; } = string.Empty;
}
