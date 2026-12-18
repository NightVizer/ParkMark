using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Configuration;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess;

public class ParkMarkDbContext : DbContext
{
    public ParkMarkDbContext(DbContextOptions<ParkMarkDbContext> options) : base(options) =>
        SpotTagLinks = new SpotTagLinks(this);

    /// <summary>Метки мест, прочитанные в текущей транзакции, и запись их правок (ВР11).</summary>
    internal SpotTagLinks SpotTagLinks { get; }

    public DbSet<AdminActionHistoryDetails> AdminActionHistoryDetails => Set<AdminActionHistoryDetails>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingHistoryDetails> BookingHistoryDetails => Set<BookingHistoryDetails>();
    public DbSet<Floor> Floors => Set<Floor>();
    public DbSet<Parking> Parkings => Set<Parking>();
    public DbSet<ParkingSpot> ParkingSpots => Set<ParkingSpot>();
    public DbSet<User> Users => Set<User>();
    public DbSet<OccupancyEvent> OccupancyEvents => Set<OccupancyEvent>();
    public DbSet<HistoryEntry> HistoryEntries => Set<HistoryEntry>();
    public DbSet<OccupancyEventHistoryDetails> OccupancyEventHistoryDetails => Set<OccupancyEventHistoryDetails>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<ScheduledTrigger> ScheduledTriggers => Set<ScheduledTrigger>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AdminQuestion> AdminQuestions => Set<AdminQuestion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new ParkingConfiguration());
        modelBuilder.ApplyConfiguration(new FloorConfiguration());
        modelBuilder.ApplyConfiguration(new ParkingSpotConfiguration());
        modelBuilder.ApplyConfiguration(new SpotStatusConfiguration());
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new BookingConfiguration());
        modelBuilder.ApplyConfiguration(new BookingHistoryDetailsConfiguration());
        modelBuilder.ApplyConfiguration(new AdminActionHistoryDetailsConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new UserTagConfiguration());
        modelBuilder.ApplyConfiguration(new AppUserTagConfiguration());
        modelBuilder.ApplyConfiguration(new SpotTagConfiguration());
        modelBuilder.ApplyConfiguration(new ParkingSpotTagConfiguration());
        modelBuilder.ApplyConfiguration(new BookingStatusConfiguration());
        modelBuilder.ApplyConfiguration(new OccupancyStatusConfiguration());
        modelBuilder.ApplyConfiguration(new OccupancySourceConfiguration());
        modelBuilder.ApplyConfiguration(new SyncResultConfiguration());
        modelBuilder.ApplyConfiguration(new OccupancyEventConfiguration());
        modelBuilder.ApplyConfiguration(new HistoryDetailKindConfiguration());
        modelBuilder.ApplyConfiguration(new HistoryActionTypeConfiguration());
        modelBuilder.ApplyConfiguration(new HistoryStatusConfiguration());
        modelBuilder.ApplyConfiguration(new HistoryEntryConfiguration());
        modelBuilder.ApplyConfiguration(new OccupancyEventHistoryDetailsConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationStatusConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationTypeConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new PushSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new SchedulerStatusConfiguration());
        modelBuilder.ApplyConfiguration(new SchedulerJobTypeConfiguration());
        modelBuilder.ApplyConfiguration(new ScheduledTriggerConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new AdminQuestionConfiguration());

    }
}
