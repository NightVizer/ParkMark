using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.DataAccess.Lookups;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Configuration
{
    internal class SpotTagConfiguration : IEntityTypeConfiguration<SpotTagLookup>
    {
        public void Configure(EntityTypeBuilder<SpotTagLookup> builder)
        {
            builder.ToTable("spot_tag");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnName("id")
                .HasConversion(LookupMapping.SpotTagConverter)
                .ValueGeneratedNever();

            builder.Property(x => x.Code).HasColumnName("code").IsRequired();

            builder.HasIndex(x => x.Code).IsUnique();

            builder.HasData(
                new SpotTagLookup(SpotTag.Invalid, "invalid"),
                new SpotTagLookup(SpotTag.ElectricVehicleCharging, "electric_vehicle_charging"));
        }
    }
}
