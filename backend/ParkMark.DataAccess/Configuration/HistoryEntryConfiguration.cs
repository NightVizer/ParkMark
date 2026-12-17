using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class HistoryEntryConfiguration : IEntityTypeConfiguration<HistoryEntry>
{
    public void Configure(EntityTypeBuilder<HistoryEntry> builder)
    {
        builder.ToTable("history_entry");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(x => x.ParkingId)
            .HasColumnName("parking_id")
            .IsRequired();
        builder.Property(x => x.ActionType)
            .HasColumnName("action_type_id")
            .HasConversion(LookupMapping.HistoryActionTypeConverter)
            .IsRequired();
        builder.Property(x => x.DetailKind)
            .HasColumnName("history_detail_kind")
            .HasConversion(LookupMapping.HistoryDetailConverter)
            .IsRequired();
        builder.Property(x => x.InitiatorUserId)
            .HasColumnName("user_id");
        builder.Property(x => x.Status)
            .HasColumnName("history_status_type")
            .HasConversion(LookupMapping.HistoryStatusConverter)
            .IsRequired();
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne<Parking>()
            .WithMany()
            .HasForeignKey(x => x.ParkingId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryActionTypeLookup>()
            .WithMany()
            .HasForeignKey(x => x.ActionType)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryDetailKindLookup>()
            .WithMany()
            .HasForeignKey(x => x.DetailKind)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.InitiatorUserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryStatusTypeLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.BookingDetails)
            .WithOne()
            .HasForeignKey<BookingHistoryDetails>(x => x.HistoryId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.OccupancyDetails)
            .WithOne()
            .HasForeignKey<OccupancyEventHistoryDetails>(x => x.HistoryId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.AdminDetails)
            .WithOne()
            .HasForeignKey<AdminActionHistoryDetails>(x => x.HistoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
