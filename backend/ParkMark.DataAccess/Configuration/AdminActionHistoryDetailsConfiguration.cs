using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class AdminActionHistoryDetailsConfiguration : IEntityTypeConfiguration<AdminActionHistoryDetails>
{
    public void Configure(EntityTypeBuilder<AdminActionHistoryDetails> builder)
    {
        builder.ToTable("admin_action_history_details");
        builder.HasKey(x => x.HistoryId);
        builder.Property(x => x.HistoryId)
            .HasColumnName("history_id")
            .ValueGeneratedNever();
        builder.Property(x => x.DetailKind)
            .HasColumnName("history_detail_kind")
            .HasConversion(LookupMapping.HistoryDetailConverter)
            .IsRequired();
        builder.Property(x => x.SpotId)
            .HasColumnName("spot_id")
            .IsRequired();
        builder.Property(x => x.AffectedUserId)
            .HasColumnName("affected_user_id");
        builder.Property(x => x.PreviousSpotStatus)
            .HasColumnName("spot_previous_state_status")
            .HasConversion(LookupMapping.SpotStatusConverter)
            .IsRequired();
        builder.Property(x => x.NewSpotStatus)
            .HasColumnName("spot_new_state_status")
            .HasConversion(LookupMapping.SpotStatusConverter)
            .IsRequired();
        builder.Property(x => x.Reason)
            .HasColumnName("reason");
        builder.Property(x => x.ActionKind)
            .HasColumnName("admin_action_kind_code")
            .HasConversion(LookupMapping.AdminActionKindConverter);

        builder.HasOne<HistoryDetailKindLookup>()
            .WithMany()
            .HasForeignKey(x => x.DetailKind)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(x => x.SpotId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SpotStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.PreviousSpotStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SpotStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.NewSpotStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AffectedUserId)
            .OnDelete(DeleteBehavior.NoAction);

    }
}
