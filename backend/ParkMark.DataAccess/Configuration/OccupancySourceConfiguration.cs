using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class OccupancySourceConfiguration : IEntityTypeConfiguration<OccupancySourceLookup>
{
    public void Configure(EntityTypeBuilder<OccupancySourceLookup> builder)
    {
        builder.ToTable("source_type");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.OccupancySourceConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<OccupancySource>()
            .Select(status => new OccupancySourceLookup(status, status.ToString())));
    }
}
