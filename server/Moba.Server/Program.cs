using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.AspNetCore.StaticFiles;
using Moba.Server.Accounts;
using Moba.Server.Config;

var builder = WebApplication.CreateBuilder(args);

// STEP-06B: Disable TCP Nagle's algorithm explicitly so 60 Hz commands & delta snapshots dispatch immediately
builder.Services.Configure<SocketTransportOptions>(options =>
{
    options.NoDelay = true;
});

builder.Services.AddServerServices(builder.Configuration);
builder.Services.AddCorsConfig(builder.Configuration);

var app = builder.Build();

// Tạo mã mời bằng dòng lệnh rồi thoát: Moba.Server --create-invites 5
int inviteCount = InviteCommand.ReadCount(args);
if (inviteCount > 0)
{
    await InviteCommand.RunAsync(app.Services, inviteCount);
    return;
}

app.UseExceptionHandler();

// Ensure every non-WebSocket HTTP response (including 401/404 status pages & REST APIs)
// carries an explicit Content-Length header so Unity WebGL UnityCache logs ZERO warnings.
app.Use(async (context, next) =>
{
    if (context.WebSockets.IsWebSocketRequest
        || HttpMethods.IsOptions(context.Request.Method)
        || HttpMethods.IsHead(context.Request.Method))
    {
        await next();
        return;
    }
    var originalBody = context.Response.Body;
    using var buffer = new MemoryStream();
    context.Response.Body = buffer;
    try
    {
        await next();
        if (!context.Response.HasStarted)
        {
            // Browser WebGL UnityWebRequest logs "[UnityCache] Response is served without Content-Length" on HTTP 204
            // because RFC HTTP/1.1 forbids Content-Length on 204. Convert browser-origin empty 204 -> 200 Content-Length: 0.
            if (context.Response.StatusCode == StatusCodes.Status204NoContent
                && buffer.Length == 0
                && context.Request.Headers.ContainsKey("Origin"))
            {
                context.Response.StatusCode = StatusCodes.Status200OK;
            }
            if (context.Response.StatusCode != StatusCodes.Status204NoContent
                && context.Response.StatusCode != StatusCodes.Status304NotModified)
            {
                context.Response.ContentLength = buffer.Length;
                if (!context.Response.Headers.ContainsKey("Access-Control-Expose-Headers"))
                {
                    context.Response.Headers["Access-Control-Expose-Headers"] = "Content-Length, Content-Encoding";
                }
            }
        }
        if (buffer.Length > 0)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
        }
    }
    finally
    {
        context.Response.Body = originalBody;
    }
});

app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// WAVE 1D: Serve pre-compressed Unity WebGL assets (.br / .gz / .wasm / .data / .bytes) with proper
// Content-Encoding, application/wasm streaming compile MIME type, and immutable caching (before routing).
var webGlContentTypes = new FileExtensionContentTypeProvider();
webGlContentTypes.Mappings[".wasm"] = "application/wasm";
webGlContentTypes.Mappings[".br"] = "application/octet-stream";
webGlContentTypes.Mappings[".gz"] = "application/octet-stream";
webGlContentTypes.Mappings[".data"] = "application/octet-stream";
webGlContentTypes.Mappings[".bytes"] = "application/octet-stream";
webGlContentTypes.Mappings[".symbols.json"] = "application/json";

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = webGlContentTypes,
    OnPrepareResponse = ctx =>
    {
        var path = ctx.File.Name;
        var headers = ctx.Context.Response.Headers;

        if (path.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "br";
            headers.Vary = "Accept-Encoding";
            if (path.EndsWith(".wasm.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/wasm";
            else if (path.EndsWith(".js.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/javascript";
            else if (path.EndsWith(".data.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/octet-stream";
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentEncoding = "gzip";
            headers.Vary = "Accept-Encoding";
            if (path.EndsWith(".wasm.gz", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/wasm";
            else if (path.EndsWith(".js.gz", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/javascript";
            else if (path.EndsWith(".data.gz", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/octet-stream";
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else if (path.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase))
        {
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else if (path.EndsWith("index.html", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".loader.js", StringComparison.OrdinalIgnoreCase))
        {
            headers.CacheControl = "no-cache";
        }
    }
});

app.UseRouting();
app.UseCors(CorsConfig.GameClientPolicy);
app.UseWebSockets(RealtimeConfig.CreateWebSocketOptions(builder.Configuration));

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Liveness không phụ thuộc SQL; readiness chỉ đạt khi kết nối được database.
app.MapHealthChecks("/health/live", HealthConfig.CreateLiveOptions());
app.MapHealthChecks("/health/ready", HealthConfig.CreateReadyOptions());

// Không tự migrate lúc khởi động; chạy dotnet ef database update bằng tay.
app.Run();

public partial class Program;
