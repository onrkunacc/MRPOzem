using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class KotaGiderHesaplama : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KotaFiyatDegisimleri",
                schema: "ozem",
                columns: table => new
                {
                    KotaFiyatDegisimID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KotaID = table.Column<int>(type: "int", nullable: false),
                    RefNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    UrunAdi = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    EskiFiyatUsd = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    YeniFiyatUsd = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    Tur = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Kaynak = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Tarih = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KullaniciAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KotaFiyatDegisimleri", x => x.KotaFiyatDegisimID);
                    table.ForeignKey(
                        name: "FK_KotaFiyatDegisimleri_Kotalar_KotaID",
                        column: x => x.KotaID,
                        principalSchema: "ozem",
                        principalTable: "Kotalar",
                        principalColumn: "KotaID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KotaGiderHesaplari",
                schema: "ozem",
                columns: table => new
                {
                    KotaGiderHesapID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KotaID = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    StokDosyaAdi = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    KurTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Kur = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    KurElle = table.Column<bool>(type: "bit", nullable: false),
                    ToplamUsd = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ToplamTl = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    KalemSayisi = table.Column<int>(type: "int", nullable: false),
                    EslesmeyenSayisi = table.Column<int>(type: "int", nullable: false),
                    ElleSayisi = table.Column<int>(type: "int", nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KotaGiderHesaplari", x => x.KotaGiderHesapID);
                    table.ForeignKey(
                        name: "FK_KotaGiderHesaplari_Kotalar_KotaID",
                        column: x => x.KotaID,
                        principalSchema: "ozem",
                        principalTable: "Kotalar",
                        principalColumn: "KotaID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KotaProformaKalemleri",
                schema: "ozem",
                columns: table => new
                {
                    KotaProformaKalemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KotaID = table.Column<int>(type: "int", nullable: false),
                    RefNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    RefAnahtar = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    UrunAdi = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    BirimFiyatUsd = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KotaProformaKalemleri", x => x.KotaProformaKalemID);
                    table.ForeignKey(
                        name: "FK_KotaProformaKalemleri_Kotalar_KotaID",
                        column: x => x.KotaID,
                        principalSchema: "ozem",
                        principalTable: "Kotalar",
                        principalColumn: "KotaID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KotaGiderHesapKalemleri",
                schema: "ozem",
                columns: table => new
                {
                    KotaGiderHesapKalemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KotaGiderHesapID = table.Column<int>(type: "int", nullable: false),
                    RefNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    RefAnahtar = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    UrunAdi = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Adet = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ProformaFiyatUsd = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    BirimFiyatUsd = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    ElleGirildi = table.Column<bool>(type: "bit", nullable: false),
                    Eslesme = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TutarUsd = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KotaGiderHesapKalemleri", x => x.KotaGiderHesapKalemID);
                    table.ForeignKey(
                        name: "FK_KotaGiderHesapKalemleri_KotaGiderHesaplari_KotaGiderHesapID",
                        column: x => x.KotaGiderHesapID,
                        principalSchema: "ozem",
                        principalTable: "KotaGiderHesaplari",
                        principalColumn: "KotaGiderHesapID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KotaFiyatDegisimleri_KotaID_Tarih",
                schema: "ozem",
                table: "KotaFiyatDegisimleri",
                columns: new[] { "KotaID", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "IX_KotaGiderHesapKalemleri_KotaGiderHesapID",
                schema: "ozem",
                table: "KotaGiderHesapKalemleri",
                column: "KotaGiderHesapID");

            migrationBuilder.CreateIndex(
                name: "IX_KotaGiderHesaplari_KotaID_Yil_Ay",
                schema: "ozem",
                table: "KotaGiderHesaplari",
                columns: new[] { "KotaID", "Yil", "Ay" });

            migrationBuilder.CreateIndex(
                name: "IX_KotaProformaKalemleri_KotaID_RefAnahtar",
                schema: "ozem",
                table: "KotaProformaKalemleri",
                columns: new[] { "KotaID", "RefAnahtar" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KotaFiyatDegisimleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "KotaGiderHesapKalemleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "KotaProformaKalemleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "KotaGiderHesaplari",
                schema: "ozem");
        }
    }
}
