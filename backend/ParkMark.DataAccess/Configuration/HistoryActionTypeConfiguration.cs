using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class HistoryActionTypeConfiguration : IEntityTypeConfiguration<HistoryActionTypeLookup>
{
    public void Configure(EntityTypeBuilder<HistoryActionTypeLookup> builder)
    {
        builder.ToTable("action_type");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.HistoryActionTypeConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<HistoryActionType>()
            .Select(status => new HistoryActionTypeLookup(status, status.ToString())));
    }
}
