using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class HastaneIhaleTakip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SgkSutKodu",
                schema: "ozem",
                table: "Tests",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HastaneIhaleleri",
                schema: "ozem",
                columns: table => new
                {
                    HastaneIhaleID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HospitalID = table.Column<int>(type: "int", nullable: false),
                    IhaleNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BaslangicAyi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BitisAyi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IhaleSutYili = table.Column<int>(type: "int", nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HastaneIhaleleri", x => x.HastaneIhaleID);
                    table.ForeignKey(
                        name: "FK_HastaneIhaleleri_Hospitals_HospitalID",
                        column: x => x.HospitalID,
                        principalSchema: "ozem",
                        principalTable: "Hospitals",
                        principalColumn: "HospitalID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HastaneIhaleKalemleri",
                schema: "ozem",
                columns: table => new
                {
                    HastaneIhaleKalemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HastaneIhaleID = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    SutKodu = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SutAnahtar = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TestAdi = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IhaleSutPuani = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IhaleTestSayisi = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HastaneIhaleKalemleri", x => x.HastaneIhaleKalemID);
                    table.ForeignKey(
                        name: "FK_HastaneIhaleKalemleri_HastaneIhaleleri_HastaneIhaleID",
                        column: x => x.HastaneIhaleID,
                        principalSchema: "ozem",
                        principalTable: "HastaneIhaleleri",
                        principalColumn: "HastaneIhaleID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tests_SgkSutKodu",
                schema: "ozem",
                table: "Tests",
                column: "SgkSutKodu");

            migrationBuilder.CreateIndex(
                name: "IX_HastaneIhaleKalemleri_HastaneIhaleID_SutAnahtar",
                schema: "ozem",
                table: "HastaneIhaleKalemleri",
                columns: new[] { "HastaneIhaleID", "SutAnahtar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HastaneIhaleleri_HospitalID_Aktif",
                schema: "ozem",
                table: "HastaneIhaleleri",
                columns: new[] { "HospitalID", "Aktif" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HastaneIhaleKalemleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "HastaneIhaleleri",
                schema: "ozem");

            migrationBuilder.DropIndex(
                name: "IX_Tests_SgkSutKodu",
                schema: "ozem",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "SgkSutKodu",
                schema: "ozem",
                table: "Tests");
        }
    }
}
