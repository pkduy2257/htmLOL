using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moba.Server.Data.Entities;

namespace Moba.Server.Data.Configurations;

public sealed class MatchParticipantRecordConfiguration : IEntityTypeConfiguration<MatchParticipantRecord>
{
    public void Configure(EntityTypeBuilder<MatchParticipantRecord> builder)
    {
        builder.ToTable("MatchParticipants");
        builder.HasKey(participant => participant.Id);
        builder.Property(participant => participant.UserName).HasMaxLength(20).IsRequired();
        builder.Property(participant => participant.Team).HasMaxLength(8).IsRequired();
        builder.Property(participant => participant.Champion).HasMaxLength(16).IsRequired();
        // Trang hồ sơ lọc theo người chơi rồi sắp theo trận mới nhất.
        builder.HasIndex(participant => participant.UserId);
        builder.HasOne(participant => participant.User)
            .WithMany()
            .HasForeignKey(participant => participant.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
