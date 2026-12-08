using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("push_subscription");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(x => x.UserId)
            .HasColumnName("user_id");
        builder.Property(x => x.Endpoint)
            .HasColumnName("endpoint");
        builder.Property(x => x.P256dh)
            .HasColumnName("p256dh");
        builder.Property(x => x.Auth)
            .HasColumnName("auth");
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();
        builder.Property(x => x.RevokedAt)
            .HasColumnName("revoked_at");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => x.Endpoint).IsUnique();
    }
}
