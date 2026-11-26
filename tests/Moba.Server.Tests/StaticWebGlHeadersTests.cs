using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

[Collection(ServerCollection.Name)]
public sealed class StaticWebGlHeadersTests(TestServerFactory factory)
{
    [Fact]
    public async Task ReleaseBrotliAssets_ReturnProperEncodingContentTypeVaryAndCacheHeaders()
    {
        string tempWebRoot = Path.Combine(Path.GetTempPath(), "moba-webgl-headers-" + Guid.NewGuid().ToString("N"));
        string buildDir = Path.Combine(tempWebRoot, "Build");
        Directory.CreateDirectory(buildDir);

        try
        {
            await File.WriteAllTextAsync(Path.Combine(tempWebRoot, "index.html"), "<!doctype html><html></html>");
            await File.WriteAllTextAsync(Path.Combine(buildDir, "Web.loader.js"), "function createUnityInstance(){}");
            await File.WriteAllBytesAsync(Path.Combine(buildDir, "hash1234.wasm.br"), new byte[] { 0x00, 0x61, 0x73, 0x6d });
            await File.WriteAllBytesAsync(Path.Combine(buildDir, "hash1234.framework.js.br"), new byte[] { 0x2f, 0x2f, 0x6a, 0x73 });
            await File.WriteAllBytesAsync(Path.Combine(buildDir, "hash1234.data.br"), new byte[] { 0x01, 0x02, 0x03, 0x04 });

            using WebApplicationFactory<Program> webFactory = factory.WithWebHostBuilder(builder =>
            {
                builder.UseWebRoot(tempWebRoot);
            });
            using HttpClient client = webFactory.CreateClient();

            // 1. *.wasm.br -> 200, Content-Encoding: br, Vary: Accept-Encoding, Content-Type: application/wasm, immutable
            using (HttpResponseMessage res = await client.GetAsync("/Build/hash1234.wasm.br"))
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.Contains("br", res.Content.Headers.ContentEncoding);
                Assert.Contains("Accept-Encoding", res.Headers.Vary);
                Assert.Equal("application/wasm", res.Content.Headers.ContentType?.MediaType);
                Assert.Equal("public, max-age=31536000, immutable", res.Headers.CacheControl?.ToString());
            }

            // 2. *.framework.js.br -> 200, Content-Encoding: br, Vary: Accept-Encoding, Content-Type: application/javascript, immutable
            using (HttpResponseMessage res = await client.GetAsync("/Build/hash1234.framework.js.br"))
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.Contains("br", res.Content.Headers.ContentEncoding);
                Assert.Contains("Accept-Encoding", res.Headers.Vary);
                Assert.Equal("application/javascript", res.Content.Headers.ContentType?.MediaType);
                Assert.Equal("public, max-age=31536000, immutable", res.Headers.CacheControl?.ToString());
            }

            // 3. *.data.br -> 200, Content-Encoding: br, Vary: Accept-Encoding, Content-Type: application/octet-stream, immutable
            using (HttpResponseMessage res = await client.GetAsync("/Build/hash1234.data.br"))
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.Contains("br", res.Content.Headers.ContentEncoding);
                Assert.Contains("Accept-Encoding", res.Headers.Vary);
                Assert.Equal("application/octet-stream", res.Content.Headers.ContentType?.MediaType);
                Assert.Equal("public, max-age=31536000, immutable", res.Headers.CacheControl?.ToString());
            }

            // 4. index.html -> 200, Cache-Control: no-cache
            using (HttpResponseMessage res = await client.GetAsync("/index.html"))
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.True(res.Headers.CacheControl?.NoCache);
            }

            // 5. Web.loader.js -> 200, Cache-Control: no-cache
            using (HttpResponseMessage res = await client.GetAsync("/Build/Web.loader.js"))
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.True(res.Headers.CacheControl?.NoCache);
            }
        }
        finally
        {
            if (Directory.Exists(tempWebRoot))
            {
                Directory.Delete(tempWebRoot, recursive: true);
            }
        }
    }
}
