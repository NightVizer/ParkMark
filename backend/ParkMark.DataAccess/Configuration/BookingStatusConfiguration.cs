using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class BookingStatusConfiguration : IEntityTypeConfiguration<BookingStatusLookup>
{
    public void Configure(EntityTypeBuilder<BookingStatusLookup> builder)
    {
        builder.ToTable("booking_status");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.BookingStatusConverter)
            .ValueGeneratedNever();
        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<BookingStatus>()
            .Select(status => new BookingStatusLookup(status, status.ToString())));
    }
}
