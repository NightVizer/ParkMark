using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class HistoryStatusConfiguration : IEntityTypeConfiguration<HistoryStatusTypeLookup>
{
    public void Configure(EntityTypeBuilder<HistoryStatusTypeLookup> builder)
    {
        builder.ToTable("history_status_type");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.HistoryStatusConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<HistoryStatus>()
            .Select(status => new HistoryStatusTypeLookup(status, status.ToString())));
    }
}
