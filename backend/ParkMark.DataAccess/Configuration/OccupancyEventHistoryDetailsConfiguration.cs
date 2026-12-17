using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class OccupancyEventHistoryDetailsConfiguration : IEntityTypeConfiguration<OccupancyEventHistoryDetails>
{
    public void Configure(EntityTypeBuilder<OccupancyEventHistoryDetails> builder)
    {
        builder.ToTable("occupancy_event_history_details");
        builder.HasKey(x => x.HistoryId);

        builder.Property(x => x.HistoryId)
            .HasColumnName("history_id")
            .ValueGeneratedNever();
        builder.Property(x => x.DetailKind)
            .HasColumnName("history_detail_kind")
            .HasConversion(LookupMapping.HistoryDetailConverter)
            .IsRequired();
        builder.Property(x => x.OccupancyEventId)
            .HasColumnName("occupancy_event_id");
        builder.Property(x => x.SpotId)
            .HasColumnName("spot_id")
            .IsRequired();
        builder.Property(x => x.ResolvesHistoryId)
            .HasColumnName("resolves_history_id");
        builder.Property(x => x.CorrectionHistoryId)
            .HasColumnName("correction_history_id");
        builder.Property(x => x.ResolutionReason)
            .HasColumnName("resolution_reason");
        builder.Property(x => x.PreviousSpotStatus)
            .HasColumnName("spot_previous_state_status")
            .HasConversion(LookupMapping.SpotStatusConverter)
            .IsRequired();
        builder.Property(x => x.NewSpotStatus)
            .HasColumnName("spot_new_state_status")
            .HasConversion(LookupMapping.SpotStatusConverter)
            .IsRequired();

        builder.HasOne<HistoryDetailKindLookup>()
            .WithMany()
            .HasForeignKey(x => x.DetailKind)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SpotStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.NewSpotStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SpotStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.PreviousSpotStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(x => x.SpotId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<OccupancyEvent>()
            .WithMany()
            .HasForeignKey(x => x.OccupancyEventId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryEntry>()
            .WithMany()
            .HasForeignKey(x => x.ResolvesHistoryId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryEntry>()
            .WithMany()
            .HasForeignKey(x => x.CorrectionHistoryId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.ResolvesHistoryId).IsUnique();
    }
}
