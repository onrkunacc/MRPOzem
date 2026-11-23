using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class YetkiTohumlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YetkiTohumlari",
                schema: "ozem",
                columns: table => new
                {
                    SayfaAnahtari = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TarihUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YetkiTohumlari", x => x.SayfaAnahtari);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "YetkiTohumlari",
                schema: "ozem");
        }
    }
}
