using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class HistoryDetailKindConfiguration : IEntityTypeConfiguration<HistoryDetailKindLookup>
{
    public void Configure(EntityTypeBuilder<HistoryDetailKindLookup> builder)
    {
        builder.ToTable("history_detail_kind");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.HistoryDetailConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<HistoryDetailKind>()
            .Select(status => new HistoryDetailKindLookup(status, status.ToString())));
    }
}
