using ComplaintManagementSystem.Backend.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ComplaintManagementSystem.Backend.Data.Configurations;

public sealed class AduanPelajarConfiguration : IEntityTypeConfiguration<AduanPelajar>
{
    public void Configure(EntityTypeBuilder<AduanPelajar> builder)
    {
        builder.ToTable("AduanPelajar", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_AduanPelajar_Description_NotBlank",
                "LEN(LTRIM(RTRIM([Description]))) > 0");

            tableBuilder.HasCheckConstraint(
                "CK_AduanPelajar_Gambar_Pair",
                "([GambarPath] IS NULL AND [GambarContentType] IS NULL) OR ([GambarPath] IS NOT NULL AND [GambarContentType] IS NOT NULL)");

            tableBuilder.HasCheckConstraint(
                "CK_AduanPelajar_GambarContentType_Allowed",
                "[GambarContentType] IS NULL OR [GambarContentType] IN (N'image/jpeg', N'image/png', N'image/webp')");

            tableBuilder.HasCheckConstraint(
                "CK_AduanPelajar_Status_Valid",
                "[Status] IN (0, 1, 2, 3)");

            tableBuilder.HasCheckConstraint(
                "CK_AduanPelajar_CatatanAdmin_NotBlank",
                "[CatatanAdmin] IS NULL OR LEN(LTRIM(RTRIM([CatatanAdmin]))) > 0");
        });

        builder.HasKey(aduan => aduan.Id);

        builder.Property(aduan => aduan.Id)
            .ValueGeneratedNever();

        builder.Property(aduan => aduan.IdRujukan)
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(aduan => aduan.IdRujukan)
            .IsUnique()
            .HasDatabaseName("UX_AduanPelajar_IdRujukan");

        builder.Property(aduan => aduan.PelajarId)
            .IsRequired();

        // Indeks komposit menyertakan Id DESC sebagai tie-breaker deterministik & sokongan Keyset Cursor.
        builder.HasIndex(aduan => new { aduan.PelajarId, aduan.CreatedAtUtc, aduan.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("IX_AduanPelajar_PelajarId_CreatedAtUtc");

        builder.HasIndex(aduan => new { aduan.PelajarId, aduan.Status, aduan.CreatedAtUtc, aduan.Id })
            .IsDescending(false, false, true, true)
            .HasDatabaseName("IX_AduanPelajar_PelajarId_Status_CreatedAtUtc");

        builder.Property(aduan => aduan.Description)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(aduan => aduan.Status)
            .HasColumnType("tinyint")
            .IsRequired();

        builder.HasIndex(aduan => new { aduan.Status, aduan.CreatedAtUtc, aduan.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("IX_AduanPelajar_Status_CreatedAtUtc");

        builder.HasIndex(aduan => new { aduan.CreatedAtUtc, aduan.Id })
            .IsDescending(true, true)
            .HasDatabaseName("IX_AduanPelajar_CreatedAtUtc");

        builder.Property(aduan => aduan.CatatanAdmin)
            .HasMaxLength(1000)
            .IsRequired(false);

        builder.Property(aduan => aduan.GambarPath)
            .HasMaxLength(260)
            .IsRequired(false);

        builder.Property(aduan => aduan.GambarContentType)
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(aduan => aduan.CreatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired();

        builder.Property(aduan => aduan.UpdatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired(false);

        builder.Property(aduan => aduan.UpdatedByAdminId)
            .IsRequired(false);

        builder.HasIndex(aduan => aduan.UpdatedByAdminId)
            .HasFilter("[UpdatedByAdminId] IS NOT NULL")
            .HasDatabaseName("IX_AduanPelajar_UpdatedByAdminId");

        builder.Property(aduan => aduan.RowVersion)
            .IsRowVersion();

        builder.HasOne(aduan => aduan.Pelajar)
            .WithMany(pelajar => pelajar.SenaraiAduan)
            .HasForeignKey(aduan => aduan.PelajarId)
            .HasConstraintName("FK_AduanPelajar_Pelajar_PelajarId")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(aduan => aduan.UpdatedByAdmin)
            .WithMany()
            .HasForeignKey(aduan => aduan.UpdatedByAdminId)
            .HasConstraintName("FK_AduanPelajar_Admin_UpdatedByAdminId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
