using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261219045032_AddAduanPelajarTable : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AduanPelajar",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IdRujukan = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PelajarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                GambarPath = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                GambarContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AduanPelajar", x => x.Id);
                table.CheckConstraint("CK_AduanPelajar_Description_NotBlank", "LEN(LTRIM(RTRIM([Description]))) > 0");
                table.CheckConstraint("CK_AduanPelajar_Gambar_Pair", "([GambarPath] IS NULL AND [GambarContentType] IS NULL) OR ([GambarPath] IS NOT NULL AND [GambarContentType] IS NOT NULL)");
                table.CheckConstraint("CK_AduanPelajar_GambarContentType_Allowed", "[GambarContentType] IS NULL OR [GambarContentType] IN (N'image/jpeg', N'image/png', N'image/webp')");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_PelajarId_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "CreatedAtUtc" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "UX_AduanPelajar_IdRujukan",
            table: "AduanPelajar",
            column: "IdRujukan",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AduanPelajar");
    }
}
