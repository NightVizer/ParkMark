using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("app_user");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(x => x.Login).HasColumnName("login").IsRequired();
        builder.Property(x => x.Role).HasColumnName("role_id");
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
        builder.Property(x => x.FirstName).HasColumnName("first_name").IsRequired();
        builder.Property(x => x.LastName).HasColumnName("last_name").IsRequired();
        builder.Property(x => x.MiddleName).HasColumnName("middle_name");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => x.Login).IsUnique();
        builder.HasIndex(x => x.EmployeeId).IsUnique();

        builder.HasOne<UserRoleLookup>()
            .WithMany()
            .HasForeignKey(x => x.Role)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Ignore(x => x.Tags);

    }
}
