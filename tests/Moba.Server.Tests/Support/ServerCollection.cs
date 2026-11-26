namespace Moba.Server.Tests.Support;

/// <summary>
/// Gom các test tích hợp vào một nhóm dùng chung <see cref="TestServerFactory"/>; xUnit chạy tuần tự trong nhóm,
/// nên các test không tranh nhau database.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ServerCollection : ICollectionFixture<TestServerFactory>
{
    public const string Name = "server";
}
