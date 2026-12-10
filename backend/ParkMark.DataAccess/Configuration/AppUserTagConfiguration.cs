using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Enities;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Configuration;

internal sealed class AppUserTagConfiguration : IEntityTypeConfiguration<AppUserTag>
{
    public void Configure(EntityTypeBuilder<AppUserTag> builder)
    {
        builder.ToTable("app_user_tag");
        builder.HasKey(x => new { x.UserId, x.UserTagId});

        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.UserTagId)
            .HasColumnName("user_tag_id")
            .HasConversion(LookupMapping.UserTagConverter);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId);
        builder.HasOne<UserTagLookup>()
            .WithMany()
            .HasForeignKey(x => x.UserTagId);
    }
}
