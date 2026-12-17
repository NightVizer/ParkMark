using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("booking");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.ParkingId).HasColumnName("parking_id").IsRequired();
        builder.Property(x => x.HeldSpotId).HasColumnName("held_spot_id");
        builder.Property(x => x.AssignedSpotId).HasColumnName("assigned_spot_id");
        builder.Property(x => x.Status)
            .HasColumnName("booking_status")
            .HasConversion(LookupMapping.BookingStatusConverter);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(x => x.AssignedAt).HasColumnName("assigned_at");
        builder.Property(x => x.ExitAt).HasColumnName("exit_at");
        builder.Property(x => x.WasExtended).HasColumnName("was_extended").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.EndReason).HasColumnName("end_reason_code").HasConversion(LookupMapping.BookingEndReasonConverter);
        builder.Property(x => x.EndedAt).HasColumnName("ended_at");

        // Страховка от гонок (ADR-0002): системный столбец PostgreSQL xmin как токен конкурентности. Новых столбцов
        // нет, модель не меняется; основная защита — блокировка парковки.
        builder.Property<uint>("RowVersion").IsRowVersion();

        builder.HasOne<BookingStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ParkingSpot>()
             .WithMany()
             .HasForeignKey(x => x.HeldSpotId)
             .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Parking>()
            .WithMany()
            .HasForeignKey(x => x.ParkingId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(x => x.AssignedSpotId)
            .OnDelete(DeleteBehavior.NoAction);

        var activeId = LookupMapping.BookingStatusConverter
            .ConvertToProviderTyped(BookingStatus.Active);
        var extensionOfferedId = LookupMapping.BookingStatusConverter
            .ConvertToProviderTyped(BookingStatus.ExtensionOffered);

        builder.HasIndex(x => x.UserId, "ux_booking_active_user_id")
            .IsUnique()
            .HasFilter($"""
            user_id IS NOT NULL
            AND booking_status IN ('{activeId:D}'::uuid, '{extensionOfferedId:D}'::uuid)
            """);
    }
}
