using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class NotificationTypeConfiguration : IEntityTypeConfiguration<NotificationTypeLookup>
{
    public void Configure(EntityTypeBuilder<NotificationTypeLookup> builder)
    {
        builder.ToTable("notification_type");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.NotificationTypeConverter)
            .ValueGeneratedNever();
        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(Enum.GetValues<NotificationType>()
            .Select(status => new NotificationTypeLookup(status, status.ToString())));
    }
}
