using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrayerTimeEngine.Core.Data.EntityFramework.Generated_Migrations;

/// <inheritdoc />
public partial class AddBackendCache : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackendCacheEntries",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                InsertInstant = table.Column<string>(type: "TEXT", nullable: true),
                RequestKey = table.Column<string>(type: "TEXT", nullable: false),
                Answer = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackendCacheEntries", x => x.ID);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BackendCacheEntries_RequestKey",
            table: "BackendCacheEntries",
            column: "RequestKey");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BackendCacheEntries");
    }
}
