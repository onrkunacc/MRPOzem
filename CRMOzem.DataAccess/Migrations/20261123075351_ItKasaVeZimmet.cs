using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ItKasaVeZimmet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AlisTarihi",
                schema: "ozem",
                table: "Assets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GarantiBitis",
                schema: "ozem",
                table: "Assets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Konum",
                schema: "ozem",
                table: "Assets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notlar",
                schema: "ozem",
                table: "Assets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ItYenilemeleri",
                schema: "ozem",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tur = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Saglayici = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BitisTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UyariGun = table.Column<int>(type: "int", nullable: false),
                    Adet = table.Column<int>(type: "int", nullable: true),
                    Tutar = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ParaBirimi = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    OtomatikYenileme = table.Column<bool>(type: "bit", nullable: false),
                    Pasif = table.Column<bool>(type: "bit", nullable: false),
                    Notlar = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OlusturmaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItYenilemeleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "KasaKayitlari",
                schema: "ozem",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SahipUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Baslik = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Adres = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    SifreSifreli = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NotSifreli = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Etiketler = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Favori = table.Column<bool>(type: "bit", nullable: false),
                    OlusturmaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GuncellemeUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SifreDegisimUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KasaKayitlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KasaKayitlari_AspNetUsers_SahipUserId",
                        column: x => x.SahipUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KasaErisimleri",
                schema: "ozem",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KasaKaydiId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Islem = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ZamanUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Ip = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KasaErisimleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KasaErisimleri_KasaKayitlari_KasaKaydiId",
                        column: x => x.KasaKaydiId,
                        principalSchema: "ozem",
                        principalTable: "KasaKayitlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_AssignmentItems_AcikZimmet",
                schema: "ozem",
                table: "AssignmentItems",
                column: "AssetId",
                unique: true,
                filter: "[ReturnedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ItYenilemeleri_BitisTarihi",
                schema: "ozem",
                table: "ItYenilemeleri",
                column: "BitisTarihi");

            migrationBuilder.CreateIndex(
                name: "IX_KasaErisimleri_KasaKaydiId_ZamanUtc",
                schema: "ozem",
                table: "KasaErisimleri",
                columns: new[] { "KasaKaydiId", "ZamanUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_KasaKayitlari_SahipUserId",
                schema: "ozem",
                table: "KasaKayitlari",
                column: "SahipUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItYenilemeleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "KasaErisimleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "KasaKayitlari",
                schema: "ozem");

            migrationBuilder.DropIndex(
                name: "UX_AssignmentItems_AcikZimmet",
                schema: "ozem",
                table: "AssignmentItems");

            migrationBuilder.DropColumn(
                name: "AlisTarihi",
                schema: "ozem",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "GarantiBitis",
                schema: "ozem",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "Konum",
                schema: "ozem",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "Notlar",
                schema: "ozem",
                table: "Assets");
        }
    }
}
