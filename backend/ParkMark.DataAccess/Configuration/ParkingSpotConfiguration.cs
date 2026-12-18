using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class ParkingSpotConfiguration : IEntityTypeConfiguration<ParkingSpot>
{
    public void Configure(EntityTypeBuilder<ParkingSpot> builder)
    {
        builder.ToTable("parking_spot");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.FloorId).HasColumnName("floor_id");
        builder.Property(x => x.Number).HasColumnName("number").IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.Status)
            .HasColumnName("spot_state_status")
            .HasConversion(LookupMapping.SpotStatusConverter);
        builder.Property(x => x.OccupantUserId).HasColumnName("user_id");
        builder.Property(x => x.OccupiedAt).HasColumnName("occupied_at");
        builder.Property(x => x.QuestionedAt).HasColumnName("questioned_at");
        builder.Property(x => x.NightConfirmedAt).HasColumnName("night_confirmed_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.HasIndex(x => new { x.FloorId, x.Number }).IsUnique();

        // Страховка от гонок (ADR-0002): системный столбец PostgreSQL xmin как токен конкурентности. Новых столбцов
        // нет, модель не меняется; основная защита — блокировка парковки.
        builder.Property<uint>("RowVersion").IsRowVersion();

        builder.HasOne<SpotStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<ParkingSpot>(x => x.OccupantUserId)
            .OnDelete(DeleteBehavior.NoAction);

    }
}
