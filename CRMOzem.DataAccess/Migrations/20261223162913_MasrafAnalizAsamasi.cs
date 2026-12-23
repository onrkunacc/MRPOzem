using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class MasrafAnalizAsamasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EskiKategori",
                table: "ExpenseDetails",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KategoriId",
                table: "ExpenseDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MasrafKartiVar",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "MasrafKategorileri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UstKategoriId = table.Column<int>(type: "int", nullable: true),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MasrafKategorileri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MasrafKategorileri_MasrafKategorileri_UstKategoriId",
                        column: x => x.UstKategoriId,
                        principalTable: "MasrafKategorileri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseDetails_KategoriId",
                table: "ExpenseDetails",
                column: "KategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_MasrafKategorileri_UstKategoriId_Ad",
                table: "MasrafKategorileri",
                columns: new[] { "UstKategoriId", "Ad" },
                unique: true,
                filter: "[UstKategoriId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseDetails_MasrafKategorileri_KategoriId",
                table: "ExpenseDetails",
                column: "KategoriId",
                principalTable: "MasrafKategorileri",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExpenseDetails_MasrafKategorileri_KategoriId",
                table: "ExpenseDetails");

            migrationBuilder.DropTable(
                name: "MasrafKategorileri");

            migrationBuilder.DropIndex(
                name: "IX_ExpenseDetails_KategoriId",
                table: "ExpenseDetails");

            migrationBuilder.DropColumn(
                name: "EskiKategori",
                table: "ExpenseDetails");

            migrationBuilder.DropColumn(
                name: "KategoriId",
                table: "ExpenseDetails");

            migrationBuilder.DropColumn(
                name: "MasrafKartiVar",
                table: "AspNetUsers");
        }
    }
}
