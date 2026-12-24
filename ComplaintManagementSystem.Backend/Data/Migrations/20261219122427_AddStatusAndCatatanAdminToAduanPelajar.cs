using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261219122427_AddStatusAndCatatanAdminToAduanPelajar : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CatatanAdmin",
            table: "AduanPelajar",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            table: "AduanPelajar",
            type: "tinyint",
            nullable: false,
            defaultValue: (byte)0);

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "Status", "CreatedAtUtc" },
            descending: new[] { false, true });

        migrationBuilder.AddCheckConstraint(
            name: "CK_AduanPelajar_CatatanAdmin_NotBlank",
            table: "AduanPelajar",
            sql: "[CatatanAdmin] IS NULL OR LEN(LTRIM(RTRIM([CatatanAdmin]))) > 0");

        migrationBuilder.AddCheckConstraint(
            name: "CK_AduanPelajar_Status_Valid",
            table: "AduanPelajar",
            sql: "[Status] IN (0, 1, 2, 3)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropCheckConstraint(
            name: "CK_AduanPelajar_CatatanAdmin_NotBlank",
            table: "AduanPelajar");

        migrationBuilder.DropCheckConstraint(
            name: "CK_AduanPelajar_Status_Valid",
            table: "AduanPelajar");

        migrationBuilder.DropColumn(
            name: "CatatanAdmin",
            table: "AduanPelajar");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "AduanPelajar");
    }
}
