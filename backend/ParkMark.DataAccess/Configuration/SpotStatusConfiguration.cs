using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class SpotStatusConfiguration : IEntityTypeConfiguration<SpotStatusLookup>
{
    public void Configure(EntityTypeBuilder<SpotStatusLookup> builder)
    {
        builder.ToTable("spot_state_status");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.SpotStatusConverter)
            .ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").IsRequired();

        builder.HasData(Enum.GetValues<SpotStatus>()
            .Select(status => new SpotStatusLookup(status, status.ToString())));
    }
}
