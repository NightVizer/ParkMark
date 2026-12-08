using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRoleLookup>
{
    public void Configure(EntityTypeBuilder<UserRoleLookup> builder)
    {
        builder.ToTable("role");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.UserRoleConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasData(
            new UserRoleLookup(UserRole.Employee, nameof(UserRole.Employee)),
            new UserRoleLookup(UserRole.Admin, nameof(UserRole.Admin)));
    }
}
