using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class BookingHistoryDetailsConfiguration : IEntityTypeConfiguration<BookingHistoryDetails>
{
    public void Configure(EntityTypeBuilder<BookingHistoryDetails> builder)
    {
        builder.ToTable("booking_history_details");
        builder.HasKey(x => x.HistoryId);
        builder.Property(x => x.HistoryId)
            .HasColumnName("history_id")
            .ValueGeneratedNever();
        builder.Property(x => x.DetailKind)
            .HasColumnName("history_detail_kind")
            .HasConversion(LookupMapping.HistoryDetailConverter)
            .IsRequired();
        builder.Property(x => x.BookingId)
            .HasColumnName("booking_id");
        builder.Property(x => x.PreviousStatus)
            .HasColumnName("previous_booking_status_id")
            .HasConversion(LookupMapping.BookingStatusConverter);
        builder.Property(x => x.NewStatus)
            .HasColumnName("new_booking_status_id")
            .HasConversion(LookupMapping.BookingStatusConverter);
        builder.Property(x => x.RefusalReasonCode)
            .HasColumnName("refusal_reason_code");

        builder.HasOne<HistoryDetailKindLookup>()
            .WithMany()
            .HasForeignKey(x => x.DetailKind)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<BookingStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.PreviousStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<BookingStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.NewStatus)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
