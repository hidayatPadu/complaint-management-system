using ComplaintManagementSystem.Backend.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ComplaintManagementSystem.Backend.Data.Configurations;

public sealed class PelajarConfiguration : IEntityTypeConfiguration<Pelajar>
{
    public void Configure(EntityTypeBuilder<Pelajar> builder)
    {
        builder.ToTable("Pelajar", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Pelajar_NoMatrik_NotBlank",
                "LEN(LTRIM(RTRIM([NoMatrik]))) > 0");

            tableBuilder.HasCheckConstraint(
                "CK_Pelajar_Email_NotBlank",
                "LEN(LTRIM(RTRIM([Email]))) > 0 AND [Email] LIKE N'%_@_%._%'");

            tableBuilder.HasCheckConstraint(
                "CK_Pelajar_Nama_NotBlank",
                "LEN(LTRIM(RTRIM([Nama]))) > 0");

            tableBuilder.HasCheckConstraint(
                "CK_Pelajar_PasswordHash_NotBlank",
                "LEN(LTRIM(RTRIM([PasswordHash]))) > 0");

            tableBuilder.HasCheckConstraint(
                "CK_Pelajar_DateOfBirth_Valid",
                "[DateOfBirth] >= '1900-01-01'");
        });

        builder.HasKey(pelajar => pelajar.Id);

        builder.Property(pelajar => pelajar.Id)
            .ValueGeneratedNever();

        builder.Property(pelajar => pelajar.NoMatrik)
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(pelajar => pelajar.NoMatrik)
            .IsUnique()
            .HasDatabaseName("UX_Pelajar_NoMatrik");

        builder.Property(pelajar => pelajar.Email)
            .HasMaxLength(256)
            .IsRequired();

        builder.HasIndex(pelajar => pelajar.Email)
            .IsUnique()
            .HasDatabaseName("UX_Pelajar_Email");

        builder.Property(pelajar => pelajar.Nama)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(pelajar => pelajar.DateOfBirth)
            .HasColumnType("date")
            .IsRequired();

        builder.Property(pelajar => pelajar.PasswordHash)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(pelajar => pelajar.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(pelajar => pelajar.CreatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired();

        builder.HasIndex(pelajar => new { pelajar.CreatedAtUtc, pelajar.Id })
            .IsDescending(true, true)
            .HasDatabaseName("IX_Pelajar_CreatedAtUtc");

        builder.Property(pelajar => pelajar.UpdatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired(false);

        builder.Property(pelajar => pelajar.RowVersion)
            .IsRowVersion();
    }
}

