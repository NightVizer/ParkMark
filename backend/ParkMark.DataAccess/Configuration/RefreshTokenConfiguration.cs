using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkMark.Models.Entity;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.DataAccess.Configuration
{
    internal class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.ToTable("refresh_token");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();
            builder.Property(x => x.UserId)
                .HasColumnName("user_id")
                .IsRequired();
            builder.Property(x => x.TokenHash)
                .HasColumnName("token_hash")
                .IsRequired();
            builder.Property(x => x.CreatedAt)
                .HasColumnName("created_at")
                .IsRequired();
            builder.Property(x => x.RevokedAt)
                .HasColumnName("revoked_at")
                .IsConcurrencyToken();
            builder.Property(x => x.ReplacedById)
                .HasColumnName("replaced_by_id");
            
            builder.HasOne<RefreshToken>()
                .WithMany()
                .HasForeignKey(x => x.ReplacedById)
                .OnDelete(DeleteBehavior.NoAction);
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => x.TokenHash).IsUnique();
        }
    }
}
