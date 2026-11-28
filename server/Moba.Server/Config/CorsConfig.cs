using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Moba.Server.Config;

/// <summary>
/// Cho phép bản build web của Unity (chạy ở origin khác) gọi REST của server.
/// Danh sách origin đọc từ cấu hình Cors:AllowedOrigins; để trống thì không origin nào được gọi.
/// </summary>
public static class CorsConfig
{
    public const string GameClientPolicy = "GameClient";

    public static IServiceCollection AddCorsConfig(this IServiceCollection services, IConfiguration configuration)
    {
        string[] origins = ReadAllowedOrigins(configuration);

        CorsPolicyBuilder policyBuilder = new CorsPolicyBuilder(origins);
        policyBuilder.AllowAnyHeader();
        policyBuilder.AllowAnyMethod();
        policyBuilder.WithExposedHeaders("Content-Length", "Content-Encoding");
        CorsPolicy policy = policyBuilder.Build();

        services.AddCors(options => options.AddPolicy(GameClientPolicy, policy));
        return services;
    }

    public static string[] ReadAllowedOrigins(IConfiguration configuration)
    {
        string[]? origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (origins == null)
        {
            return new string[0];
        }
        return origins;
    }
}
