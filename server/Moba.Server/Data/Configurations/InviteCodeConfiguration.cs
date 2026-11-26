using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moba.Server.Data.Entities;

namespace Moba.Server.Data.Configurations;

public sealed class InviteCodeConfiguration : IEntityTypeConfiguration<InviteCode>
{
    public void Configure(EntityTypeBuilder<InviteCode> builder)
    {
        builder.ToTable("InviteCodes");
        builder.HasKey(invite => invite.Id);
        builder.Property(invite => invite.Code).HasMaxLength(16).IsRequired();
        builder.HasIndex(invite => invite.Code).IsUnique();
        builder.HasOne(invite => invite.UsedByUser)
            .WithMany()
            .HasForeignKey(invite => invite.UsedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
