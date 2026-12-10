using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class NotificationStatusConfiguration : IEntityTypeConfiguration<NotificationStatusLookup>
{
    public void Configure(EntityTypeBuilder<NotificationStatusLookup> builder)
    {
        builder.ToTable("notification_status");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.NotificationStatusConverter)
            .ValueGeneratedNever();
        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<NotificationStatus>()
            .Select(status => new NotificationStatusLookup(status, status.ToString())));
    }
}
