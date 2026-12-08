using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class OccupancyStatusConfiguration : IEntityTypeConfiguration<OccupancyStatusLookup>
{
    public void Configure(EntityTypeBuilder<OccupancyStatusLookup> builder)
    {
        builder.ToTable("occupancy_status");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.OccupancyStatusConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<OccupancyStatus>()
            .Select(status => new OccupancyStatusLookup(status, status.ToString())));
    }
}
