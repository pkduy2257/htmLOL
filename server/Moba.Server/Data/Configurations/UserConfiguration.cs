using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moba.Server.Data.Entities;

namespace Moba.Server.Data.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.UserName).HasMaxLength(20).IsRequired();
        builder.Property(user => user.NormalizedUserName).HasMaxLength(20).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(256).IsRequired();
        builder.HasIndex(user => user.NormalizedUserName).IsUnique();
    }
}
