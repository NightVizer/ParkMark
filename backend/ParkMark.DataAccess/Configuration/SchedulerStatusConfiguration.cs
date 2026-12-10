using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class SchedulerStatusConfiguration : IEntityTypeConfiguration<SchedulerStatusLookup>
{
    public void Configure(EntityTypeBuilder<SchedulerStatusLookup> builder)
    {
        builder.ToTable("scheduler_status");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.SchedulerStatusConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<SchedulerStatus>()
            .Select(status => new SchedulerStatusLookup(status, status.ToString())));
    }
}
