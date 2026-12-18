using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class ScheduledTriggerConfiguration : IEntityTypeConfiguration<ScheduledTrigger>
{
    private const string BookingIdField = "_bookingId";
    private const string ParkingSpotIdField = "_parkingSpotId";
    private const string ParkingIdField = "_parkingId";
    private const string NotificationIdField = "_notificationId";

    public void Configure(EntityTypeBuilder<ScheduledTrigger> builder)
    {
        var jobTypeConverter = LookupMapping.SchedulerJobTypeConverter;
        var statusConverter = LookupMapping.SchedulerStatusConverter;
        var bookingDeadlineId = jobTypeConverter.ConvertToProviderTyped(SchedulerJobType.BookingDeadline);
        var spotCheckId = jobTypeConverter.ConvertToProviderTyped(SchedulerJobType.SpotCheck);
        var parkingMidnightId = jobTypeConverter.ConvertToProviderTyped(SchedulerJobType.ParkingMidnight);
        var notificationRetryId = jobTypeConverter.ConvertToProviderTyped(SchedulerJobType.NotificationRetry);
        var bookingReminderId = jobTypeConverter.ConvertToProviderTyped(SchedulerJobType.BookingReminder);
        var pendingId = statusConverter.ConvertToProviderTyped(SchedulerStatus.Pending);

        builder.ToTable("scheduler", table =>
            table.HasCheckConstraint("ck_scheduler_target_matches_job_type", $"""
                num_nonnulls(booking_id, parking_spot_id, parking_id, notification_id) = 1
                AND (
                    (job_type_id = '{bookingDeadlineId:D}'::uuid AND booking_id IS NOT NULL)
                    OR (job_type_id = '{spotCheckId:D}'::uuid AND parking_spot_id IS NOT NULL)
                    OR (job_type_id = '{parkingMidnightId:D}'::uuid AND parking_id IS NOT NULL)
                    OR (job_type_id = '{notificationRetryId:D}'::uuid AND notification_id IS NOT NULL)
                    OR (job_type_id = '{bookingReminderId:D}'::uuid AND booking_id IS NOT NULL)
                )
                """));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(x => x.JobType)
            .HasColumnName("job_type_id")
            .HasConversion(jobTypeConverter)
            .IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion(statusConverter)
            .IsRequired();
        builder.Property(x => x.RunAt)
            .HasColumnName("run_at")
            .IsRequired();
        builder.Property(x => x.FailedAttempts)
            .HasColumnName("failed_attempts")
            .HasDefaultValue(0)
            .IsRequired();
        builder.Property(x => x.RetryAfter)
            .HasColumnName("retry_after");

        builder.Property(x => x.DeliveryLeaseUntil).HasColumnName("delivery_lease_until");

        builder.Ignore(x => x.TargetId);
        builder.Property<Guid?>(BookingIdField).HasColumnName("booking_id");
        builder.Property<Guid?>(ParkingSpotIdField).HasColumnName("parking_spot_id");
        builder.Property<Guid?>(ParkingIdField).HasColumnName("parking_id");
        builder.Property<Guid?>(NotificationIdField).HasColumnName("notification_id");

        builder.HasOne<SchedulerJobTypeLookup>()
            .WithMany()
            .HasForeignKey(x => x.JobType)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<SchedulerStatusLookup>()
            .WithMany()
            .HasForeignKey(x => x.Status)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(BookingIdField)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(ParkingSpotIdField)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Parking>()
            .WithMany()
            .HasForeignKey(ParkingIdField)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Notification>()
            .WithMany()
            .HasForeignKey(NotificationIdField)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(BookingIdField)
            .HasDatabaseName("ux_scheduler_pending_booking_deadline")
            .IsUnique()
            .HasFilter($"""
                booking_id IS NOT NULL
                AND job_type_id = '{bookingDeadlineId:D}'::uuid
                AND status = '{pendingId:D}'::uuid
                """);
    }
}
