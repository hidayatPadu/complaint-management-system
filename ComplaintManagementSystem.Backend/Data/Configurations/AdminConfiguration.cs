using ComplaintManagementSystem.Backend.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ComplaintManagementSystem.Backend.Data.Configurations;

public sealed class AdminConfiguration : IEntityTypeConfiguration<Admin>
{
    public void Configure(EntityTypeBuilder<Admin> builder)
    {
        builder.ToTable("Admin", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Admin_Email_NotBlank",
                "LEN(LTRIM(RTRIM([Email]))) > 0 AND [Email] LIKE N'%_@_%._%'");

            tableBuilder.HasCheckConstraint(
                "CK_Admin_Nama_NotBlank",
                "LEN(LTRIM(RTRIM([Nama]))) > 0");

            tableBuilder.HasCheckConstraint(
                "CK_Admin_PasswordHash_NotBlank",
                "LEN(LTRIM(RTRIM([PasswordHash]))) > 0");
        });

        builder.HasKey(admin => admin.Id);

        builder.Property(admin => admin.Id)
            .ValueGeneratedNever();

        builder.Property(admin => admin.Email)
            .HasMaxLength(256)
            .IsRequired();

        builder.HasIndex(admin => admin.Email)
            .IsUnique()
            .HasDatabaseName("UX_Admin_Email");

        builder.Property(admin => admin.Nama)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(admin => admin.PasswordHash)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(admin => admin.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(admin => admin.CreatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired();

        builder.Property(admin => admin.UpdatedAtUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired(false);

        builder.Property(admin => admin.RowVersion)
            .IsRowVersion();
    }
}

