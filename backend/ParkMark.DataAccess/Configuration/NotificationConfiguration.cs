using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notification");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(x => x.UserId)
            .HasColumnName("user_id")
            .IsRequired();
        builder.Property(x => x.HistoryId)
            .HasColumnName("history_id");
        builder.Property(x => x.Type)
            .HasColumnName("notification_type_id")
            .HasConversion(LookupMapping.NotificationTypeConverter)
            .IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("notification_status_id")
            .HasConversion(LookupMapping.NotificationStatusConverter)
            .IsRequired();
        builder.Property(x => x.Title)
            .HasColumnName("title")
            .IsRequired();
        builder.Property(x => x.Body)
            .HasColumnName("body")
            .IsRequired();
        builder.Property(x => x.Reason)
            .HasColumnName("reason");
        builder.Property(x => x.DedupKey)
            .HasColumnName("dedup_key")
            .IsRequired();
        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(x => x.PushExpiresAt).HasColumnName("push_expires_at");
        builder.Property(x => x.SentAt)
            .HasColumnName("sent_at");
        builder.Property(x => x.ReadAt)
            .HasColumnName("read_at");
        builder.Property(x => x.DeliveryAttempt)
            .HasColumnName("delivery_attempt")
            .HasDefaultValue(0)
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryEntry>()
            .WithMany()
            .HasForeignKey(x => x.HistoryId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<NotificationStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<NotificationTypeLookup>()
            .WithMany()
            .HasForeignKey(x => x.Type)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => new { x.UserId, x.DedupKey }).IsUnique();
    }
}
