using System.Net;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

[Collection(ServerCollection.Name)]
public sealed class HealthTests(TestServerFactory factory)
{
    [Fact]
    public async Task Live_Tra200()
    {
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_CoDatabase_Tra200()
    {
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
