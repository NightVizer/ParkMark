using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class AdminQuestionConfiguration : IEntityTypeConfiguration<AdminQuestion>
{
    public void Configure(EntityTypeBuilder<AdminQuestion> builder)
    {
        builder.ToTable("admin_question", table =>
        {
            table.HasCheckConstraint(
                "ck_admin_question_answer_closed",
                "answer IS NULL OR closed_at IS NOT NULL");
            table.HasCheckConstraint(
                "ck_admin_question_times",
                "created_at >= occupancy_version AND (closed_at IS NULL OR closed_at >= created_at)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.SpotId).HasColumnName("parking_spot_id").IsRequired();
        builder.Property(x => x.OwnerId).HasColumnName("owner_user_id").IsRequired();
        builder.Property(x => x.AdminId).HasColumnName("admin_user_id").IsRequired();
        builder.Property(x => x.AdminActionId).HasColumnName("admin_action_id").IsRequired();
        builder.Property(x => x.HistoryId).HasColumnName("history_id").IsRequired();
        builder.Property(x => x.ParkingDay).HasColumnName("parking_day").IsRequired();
        builder.Property(x => x.OccupancyVersion).HasColumnName("occupancy_version").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(x => x.ClosedAt).HasColumnName("closed_at");
        builder.Property(x => x.Answer).HasColumnName("answer");
        builder.Ignore(x => x.IsOpen);

        builder.HasOne<ParkingSpot>()
            .WithMany()
            .HasForeignKey(x => x.SpotId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<HistoryEntry>()
            .WithMany()
            .HasForeignKey(x => x.HistoryId)
            .OnDelete(DeleteBehavior.NoAction);

        // Открытый вопрос у места один: второй параллельный вопрос отклоняется при фиксации.
        builder.HasIndex(x => x.SpotId)
            .IsUnique()
            .HasFilter("closed_at IS NULL")
            .HasDatabaseName("ux_admin_question_open_spot");
    }
}
