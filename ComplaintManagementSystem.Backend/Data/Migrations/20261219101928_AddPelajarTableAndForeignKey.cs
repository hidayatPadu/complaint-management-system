using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261219101928_AddPelajarTableAndForeignKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Pelajar",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                NoMatrik = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Nama = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Pelajar", x => x.Id);
                table.CheckConstraint("CK_Pelajar_DateOfBirth_Valid", "[DateOfBirth] >= '1900-01-01'");
                table.CheckConstraint("CK_Pelajar_Email_NotBlank", "LEN(LTRIM(RTRIM([Email]))) > 0 AND [Email] LIKE N'%_@_%._%'");
                table.CheckConstraint("CK_Pelajar_Nama_NotBlank", "LEN(LTRIM(RTRIM([Nama]))) > 0");
                table.CheckConstraint("CK_Pelajar_NoMatrik_NotBlank", "LEN(LTRIM(RTRIM([NoMatrik]))) > 0");
                table.CheckConstraint("CK_Pelajar_PasswordHash_NotBlank", "LEN(LTRIM(RTRIM([PasswordHash]))) > 0");
            });

        migrationBuilder.CreateIndex(
            name: "UX_Pelajar_Email",
            table: "Pelajar",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_Pelajar_NoMatrik",
            table: "Pelajar",
            column: "NoMatrik",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AduanPelajar_Pelajar_PelajarId",
            table: "AduanPelajar",
            column: "PelajarId",
            principalTable: "Pelajar",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AduanPelajar_Pelajar_PelajarId",
            table: "AduanPelajar");

        migrationBuilder.DropTable(
            name: "Pelajar");
    }
}
