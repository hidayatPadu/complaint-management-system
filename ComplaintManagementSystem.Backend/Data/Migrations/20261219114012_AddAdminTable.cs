using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261219114012_AddAdminTable : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Admin",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Nama = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Admin", x => x.Id);
                table.CheckConstraint("CK_Admin_Email_NotBlank", "LEN(LTRIM(RTRIM([Email]))) > 0 AND [Email] LIKE N'%_@_%._%'");
                table.CheckConstraint("CK_Admin_Nama_NotBlank", "LEN(LTRIM(RTRIM([Nama]))) > 0");
                table.CheckConstraint("CK_Admin_PasswordHash_NotBlank", "LEN(LTRIM(RTRIM([PasswordHash]))) > 0");
            });

        migrationBuilder.CreateIndex(
            name: "UX_Admin_Email",
            table: "Admin",
            column: "Email",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Admin");
    }
}
