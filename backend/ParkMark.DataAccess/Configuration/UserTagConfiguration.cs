using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;

namespace ParkMark.DataAccess.Configuration;

internal sealed class UserTagConfiguration : IEntityTypeConfiguration<UserTagLookup>
{
    public void Configure(EntityTypeBuilder<UserTagLookup> builder)
    {
        builder.ToTable("user_tag");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasConversion(LookupMapping.UserTagConverter)
            .ValueGeneratedNever();
        builder.Property(x => x.Name)
            .HasColumnName("tag")
            .IsRequired();

        builder.HasIndex(x => x.Name)
            .IsUnique();

        builder.HasData(
            new UserTagLookup(UserTag.Disability, nameof(UserTag.Disability)),
            new UserTagLookup(UserTag.ElectricVehicle, nameof(UserTag.ElectricVehicle)));
    }
}
