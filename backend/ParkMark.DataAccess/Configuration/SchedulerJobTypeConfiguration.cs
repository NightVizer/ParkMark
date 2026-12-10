using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class SchedulerJobTypeConfiguration : IEntityTypeConfiguration<SchedulerJobTypeLookup>
{
    public void Configure(EntityTypeBuilder<SchedulerJobTypeLookup> builder)
    {
        builder.ToTable("scheduler_job_type");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.SchedulerJobTypeConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<SchedulerJobType>()
            .Select(type => new SchedulerJobTypeLookup(type, type.ToString())));

        builder.HasIndex(x => x.Name).IsUnique();
    }
}
