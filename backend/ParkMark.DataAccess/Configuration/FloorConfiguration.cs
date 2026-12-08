using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class FloorConfiguration : IEntityTypeConfiguration<Floor>
{
    public void Configure(EntityTypeBuilder<Floor> builder)
    {
        builder.ToTable("floor");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ParkingId).HasColumnName("parking_id").IsRequired();
        builder.Property(x => x.Number).HasColumnName("number").IsRequired();
        builder.HasIndex(x => new { x.ParkingId, x.Number }).IsUnique();

        builder.HasMany(x => x.Spots)
            .WithOne()
            .HasForeignKey(x => x.FloorId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(x => x.Spots)
            .HasField("_spots")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
