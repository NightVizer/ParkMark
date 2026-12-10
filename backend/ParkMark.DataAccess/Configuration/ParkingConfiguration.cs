using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class ParkingConfiguration : IEntityTypeConfiguration<Parking>
{
    public void Configure(EntityTypeBuilder<Parking> builder)
    {
        builder.ToTable("parking");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").IsRequired();
        builder.Property(x => x.TimeZoneId).HasColumnName("time_zone").IsRequired();
        builder.Property(x => x.AlternativeAddress).HasColumnName("alternative_address").IsRequired();

        builder.HasMany(x => x.Floors)
            .WithOne()
            .HasForeignKey(p => p.ParkingId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(x => x.Floors)
           .HasField("_floors")
           .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
