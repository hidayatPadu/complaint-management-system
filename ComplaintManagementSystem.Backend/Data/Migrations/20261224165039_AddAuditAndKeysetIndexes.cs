using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplaintManagementSystem.Backend.Data.Migrations;

/// <inheritdoc />
public partial class _20261224165039_AddAuditAndKeysetIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Pelajar_CreatedAtUtc",
            table: "Pelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_PelajarId_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.AddColumn<Guid>(
            name: "UpdatedByAdminId",
            table: "AduanPelajar",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Pelajar_CreatedAtUtc",
            table: "Pelajar",
            columns: new[] { "CreatedAtUtc", "Id" },
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "CreatedAtUtc", "Id" },
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_PelajarId_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "CreatedAtUtc", "Id" },
            descending: new[] { false, true, true });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "Status", "CreatedAtUtc", "Id" },
            descending: new[] { false, false, true, true });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "Status", "CreatedAtUtc", "Id" },
            descending: new[] { false, true, true });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_UpdatedByAdminId",
            table: "AduanPelajar",
            column: "UpdatedByAdminId",
            filter: "[UpdatedByAdminId] IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_AduanPelajar_Admin_UpdatedByAdminId",
            table: "AduanPelajar",
            column: "UpdatedByAdminId",
            principalTable: "Admin",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.Sql(
            """
            IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE database_id = DB_ID()) = 0
            BEGIN
                DECLARE @sql nvarchar(max) =
                    N'ALTER DATABASE ' + QUOTENAME(DB_NAME()) + N' SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;';
                EXEC(@sql);
            END
            """,
            suppressTransaction: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AduanPelajar_Admin_UpdatedByAdminId",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_Pelajar_CreatedAtUtc",
            table: "Pelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_PelajarId_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar");

        migrationBuilder.DropIndex(
            name: "IX_AduanPelajar_UpdatedByAdminId",
            table: "AduanPelajar");

        migrationBuilder.DropColumn(
            name: "UpdatedByAdminId",
            table: "AduanPelajar");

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
            name: "IX_AduanPelajar_PelajarId_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "CreatedAtUtc" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_PelajarId_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "PelajarId", "Status", "CreatedAtUtc" },
            descending: new[] { false, false, true });

        migrationBuilder.CreateIndex(
            name: "IX_AduanPelajar_Status_CreatedAtUtc",
            table: "AduanPelajar",
            columns: new[] { "Status", "CreatedAtUtc" },
            descending: new[] { false, true });
    }
}
