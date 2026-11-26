using Microsoft.EntityFrameworkCore;

namespace Moba.Server.Data;

/// <summary>
/// Cơ sở dữ liệu của game: tài khoản và lịch sử trận. Phòng, chat và trạng thái trận đang đấu
/// nằm trong bộ nhớ, không lưu ở đây.
/// </summary>
public sealed class GameDbContext(DbContextOptions<GameDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GameDbContext).Assembly);
    }
}
