using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moba.Server.Data.Entities;

namespace Moba.Server.Data.Configurations;

public sealed class MatchRecordConfiguration : IEntityTypeConfiguration<MatchRecord>
{
    public void Configure(EntityTypeBuilder<MatchRecord> builder)
    {
        builder.ToTable("Matches");
        builder.HasKey(match => match.Id);
        builder.Property(match => match.RoomCode).HasMaxLength(8).IsRequired();
        builder.Property(match => match.WinnerTeam).HasMaxLength(8).IsRequired();
        builder.Property(match => match.EndReason).HasMaxLength(32).IsRequired();
        builder.HasIndex(match => match.EndedAt);
        builder.HasMany(match => match.Participants)
            .WithOne(participant => participant.Match)
            .HasForeignKey(participant => participant.MatchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
