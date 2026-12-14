using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class OccupancyEventConfiguration : IEntityTypeConfiguration<OccupancyEvent>
{
    public void Configure(EntityTypeBuilder<OccupancyEvent> builder)
    {
        builder.ToTable("occupancy_event", table =>
        {
            table.HasCheckConstraint(
                "ck_occupancy_event_result_pair",
                "(sync_result_id IS NULL) = (result_recorded_at IS NULL)");
            table.HasCheckConstraint(
                "ck_occupancy_event_result_time",
                "result_recorded_at IS NULL OR result_recorded_at >= server_received_at");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.SpotId).HasColumnName("parking_spot_id").IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("occupancy_status")
            .HasConversion(LookupMapping.OccupancyStatusConverter)
            .IsRequired();
        builder.Property(x => x.Source)
            .HasColumnName("source_type_id")
            .HasConversion(LookupMapping.OccupancySourceConverter)
            .IsRequired();
        builder.Property(x => x.SyncResult)
            .HasConversion(LookupMapping.SyncResultConverter)
            .HasColumnName("sync_result_id");
        builder.Property(x => x.DeviceCreatedAt).HasColumnName("device_created_at").IsRequired();
        builder.Property(x => x.ClientEventId).HasColumnName("client_event_id").IsRequired();
        builder.Property(x => x.ServerReceivedAt).HasColumnName("server_received_at").IsRequired();
        builder.Property(x => x.ResultRecordedAt).HasColumnName("result_recorded_at");
        builder.Property(x => x.ReasonCode).HasColumnName("reason_code");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(x => x.SpotId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<OccupancyStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<OccupancySourceLookup>()
            .WithMany()
            .HasForeignKey(x => x.Source)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<SyncResultLookup>()
            .WithMany()
            .HasForeignKey(x => x.SyncResult)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => x.ClientEventId).IsUnique();
    }
}
