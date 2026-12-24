using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261219140148_OptimizeQueryIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Pelajar_CreatedAtUtc",
            table: "Pelajar",
            column: "CreatedAtUtc",
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_CreatedAtUtc",
            table: "AduanPelajar",
            column: "CreatedAtUtc",
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "Status", "CreatedAtUtc" },
            descending: new[] { false, false, true });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Pelajar_CreatedAtUtc",
            table: "Pelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar");
    }
}
