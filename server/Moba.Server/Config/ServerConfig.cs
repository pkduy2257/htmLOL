using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Moba.Server.Accounts;
using Moba.Server.Chat;
using Moba.Server.Data;
using Moba.Server.Errors;
using Moba.Server.Health;
using Moba.Server.History;
using Moba.Server.Matches;
using Moba.Server.Realtime;
using Moba.Server.Rooms;

namespace Moba.Server.Config;

/// <summary>
/// Đăng ký dịch vụ của server: controller, xác thực, cơ sở dữ liệu, kiểm tra sức khỏe, phòng, chat và WebSocket.
/// </summary>
public static class ServerConfig
{
    private const int MinSigningKeyBytes = 32;

    public static IServiceCollection AddServerServices(this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Thiếu chuỗi kết nối ConnectionStrings:Default.");
        }

        services.AddControllers();
        services.Configure<ApiBehaviorOptions>(ConfigureValidationResponse);
        services.AddProblemDetails();
        services.AddExceptionHandler<GameExceptionHandler>();

        services.AddDbContext<GameDbContext>(options => options.UseSqlServer(connectionString));

        string[] readyTags = new string[] { HealthConfig.ReadyTag };
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", HealthStatus.Unhealthy, readyTags);

        AddAuthentication(services, configuration);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenService>();
        services.AddSingleton<AuthSecurityGuard>();
        services.AddScoped<AccountService>();
        services.AddScoped<InviteService>();
        services.AddScoped<MatchHistoryService>();

        services.AddSingleton<RealtimeTicketStore>();
        services.AddSingleton<ConnectionHub>();
        services.AddSingleton<IRoomNotifier>(provider => provider.GetRequiredService<ConnectionHub>());
        services.AddSingleton<RealtimeConnectionHandler>();

        services.AddSingleton<RoomService>();
        services.AddSingleton<ChatService>();
        services.AddSingleton<MatchService>();
        services.AddHostedService<RoomMaintenanceService>();
        services.AddHostedService<MatchLoopService>();

        return services;
    }

    private static void AddAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(JwtSettings.SectionName);
        JwtSettings settings = section.Get<JwtSettings>() ?? new JwtSettings();
        if (Encoding.UTF8.GetByteCount(settings.SigningKey) < MinSigningKeyBytes)
        {
            throw new InvalidOperationException("Jwt:SigningKey phải dài ít nhất " + MinSigningKeyBytes + " byte.");
        }
        services.Configure<JwtSettings>(section);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Giữ nguyên tên claim "sub", "unique_name" thay vì đổi sang tên dài kiểu WS-Federation.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });
        services.AddAuthorization();
    }

    /// <summary>
    /// Lỗi kiểm tra dữ liệu đầu vào cũng mang trường "code" như mọi lỗi khác, để client xử lý một kiểu.
    /// </summary>
    private static void ConfigureValidationResponse(ApiBehaviorOptions options)
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            ValidationProblemDetails problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Dữ liệu gửi lên không hợp lệ."
            };
            problem.Extensions["code"] = ErrorCode.VALIDATION_FAILED.ToString();
            return new BadRequestObjectResult(problem);
        };
    }
}
