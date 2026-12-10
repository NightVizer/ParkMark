using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class SyncResultConfiguration : IEntityTypeConfiguration<SyncResultLookup>
{
    public void Configure(EntityTypeBuilder<SyncResultLookup> builder)
    {
        builder.ToTable("sync_result");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.SyncResultConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<SyncResult>()
            .Select(status => new SyncResultLookup(status, status.ToString())));
    }
}
