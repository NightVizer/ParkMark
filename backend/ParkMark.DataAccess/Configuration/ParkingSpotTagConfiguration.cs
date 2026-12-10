using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Enities;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models.Entity;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Configuration
{
    internal class ParkingSpotTagConfiguration : IEntityTypeConfiguration<ParkingSpotTag>
    {
        public void Configure(EntityTypeBuilder<ParkingSpotTag> builder)
        {
            builder.ToTable("parking_spot_tag");
            builder.HasKey(x => new { x.SpotId, x.SpotTagId });

            builder.Property(x => x.SpotId)
                .HasColumnName("parking_spot_id");

            builder.Property(x => x.SpotTagId)
                .HasColumnName("spot_tag_id")
                .HasConversion(LookupMapping.SpotTagConverter);

            builder.HasOne<ParkingSpot>()
                .WithMany()
                .HasForeignKey(x => x.SpotId);

            builder.HasOne<SpotTagLookup>()
                .WithMany()
                .HasForeignKey(x => x.SpotTagId);
        }
    }
}
