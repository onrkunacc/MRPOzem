using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class CihazTakip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cihazlar",
                schema: "ozem",
                columns: table => new
                {
                    CihazID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    SeriNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SeriAnahtar = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    MalzemeKodu = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Tur = table.Column<int>(type: "int", nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cihazlar", x => x.CihazID);
                    table.ForeignKey(
                        name: "FK_Cihazlar_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FaturaKontrolDonemleri",
                schema: "ozem",
                columns: table => new
                {
                    FaturaKontrolDonemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    Donem = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KapanisTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KapatanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    OzetJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FaturaKontrolDonemleri", x => x.FaturaKontrolDonemID);
                    table.ForeignKey(
                        name: "FK_FaturaKontrolDonemleri_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GelenFaturalar",
                schema: "ozem",
                columns: table => new
                {
                    GelenFaturaID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    FaturaNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Ettn = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Tip = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SaticiVkn = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FaturaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Donem = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SapFaturaNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SapSozlesmeNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SapAnahtar = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MusteriNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    MusteriAnahtar = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MusteriAd = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    SiparisRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SiparisTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VadeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VadeGun = table.Column<int>(type: "int", nullable: true),
                    ParaBirimi = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    UsdKuru = table.Column<decimal>(type: "decimal(18,6)", nullable: true),
                    EurKuru = table.Column<decimal>(type: "decimal(18,6)", nullable: true),
                    KdvHaric = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Odenecek = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    KapsamDisi = table.Column<bool>(type: "bit", nullable: false),
                    Karar = table.Column<int>(type: "int", nullable: false),
                    KararNotu = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    KararVerenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    KararTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    KararIzi = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DosyaAdi = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    YuklemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    YukleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GelenFaturalar", x => x.GelenFaturaID);
                    table.ForeignKey(
                        name: "FK_GelenFaturalar_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TakipDosyalari",
                schema: "ozem",
                columns: table => new
                {
                    TakipDosyasiID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<int>(type: "int", nullable: false),
                    KotaID = table.Column<int>(type: "int", nullable: true),
                    IhaleNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BaslangicTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BitisTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Sorumlu = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TakipDosyalari", x => x.TakipDosyasiID);
                    table.ForeignKey(
                        name: "FK_TakipDosyalari_Kotalar_KotaID",
                        column: x => x.KotaID,
                        principalSchema: "ozem",
                        principalTable: "Kotalar",
                        principalColumn: "KotaID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TakipDosyalari_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TedarikciMalzemeleri",
                schema: "ozem",
                columns: table => new
                {
                    TedarikciMalzemeID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    MalzemeKodu = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Anahtar = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Tanim = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    BedelTuru = table.Column<int>(type: "int", nullable: false),
                    KdvOrani = table.Column<decimal>(type: "decimal(9,2)", nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TedarikciMalzemeleri", x => x.TedarikciMalzemeID);
                    table.ForeignKey(
                        name: "FK_TedarikciMalzemeleri_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TedarikciMusteriNolari",
                schema: "ozem",
                columns: table => new
                {
                    TedarikciMusteriNoID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TedarikciID = table.Column<int>(type: "int", nullable: false),
                    MusteriNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Anahtar = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    HospitalID = table.Column<int>(type: "int", nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TedarikciMusteriNolari", x => x.TedarikciMusteriNoID);
                    table.ForeignKey(
                        name: "FK_TedarikciMusteriNolari_Hospitals_HospitalID",
                        column: x => x.HospitalID,
                        principalSchema: "ozem",
                        principalTable: "Hospitals",
                        principalColumn: "HospitalID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TedarikciMusteriNolari_Tedarikciler_TedarikciID",
                        column: x => x.TedarikciID,
                        principalSchema: "ozem",
                        principalTable: "Tedarikciler",
                        principalColumn: "TedarikciID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GelenFaturaSatirlari",
                schema: "ozem",
                columns: table => new
                {
                    GelenFaturaSatirID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GelenFaturaID = table.Column<int>(type: "int", nullable: false),
                    SatirNo = table.Column<int>(type: "int", nullable: false),
                    MalzemeKodu = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MalzemeAnahtar = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Tanim = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ModelMetni = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    SeriNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    SeriAnahtar = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Miktar = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Tutar = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    KdvOrani = table.Column<decimal>(type: "decimal(9,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GelenFaturaSatirlari", x => x.GelenFaturaSatirID);
                    table.ForeignKey(
                        name: "FK_GelenFaturaSatirlari_GelenFaturalar_GelenFaturaID",
                        column: x => x.GelenFaturaID,
                        principalSchema: "ozem",
                        principalTable: "GelenFaturalar",
                        principalColumn: "GelenFaturaID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CihazYerlesimleri",
                schema: "ozem",
                columns: table => new
                {
                    CihazYerlesimID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CihazID = table.Column<int>(type: "int", nullable: false),
                    HospitalID = table.Column<int>(type: "int", nullable: false),
                    TakipDosyasiID = table.Column<int>(type: "int", nullable: true),
                    Mulkiyet = table.Column<int>(type: "int", nullable: false),
                    BaslangicTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BitisTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BirimId = table.Column<int>(type: "int", nullable: true),
                    Konum = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CihazYerlesimleri", x => x.CihazYerlesimID);
                    table.ForeignKey(
                        name: "FK_CihazYerlesimleri_Birimler_BirimId",
                        column: x => x.BirimId,
                        principalSchema: "ozem",
                        principalTable: "Birimler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CihazYerlesimleri_Cihazlar_CihazID",
                        column: x => x.CihazID,
                        principalSchema: "ozem",
                        principalTable: "Cihazlar",
                        principalColumn: "CihazID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CihazYerlesimleri_Hospitals_HospitalID",
                        column: x => x.HospitalID,
                        principalSchema: "ozem",
                        principalTable: "Hospitals",
                        principalColumn: "HospitalID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CihazYerlesimleri_TakipDosyalari_TakipDosyasiID",
                        column: x => x.TakipDosyasiID,
                        principalSchema: "ozem",
                        principalTable: "TakipDosyalari",
                        principalColumn: "TakipDosyasiID");
                });

            migrationBuilder.CreateTable(
                name: "Sozlesmeler",
                schema: "ozem",
                columns: table => new
                {
                    SozlesmeID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TakipDosyasiID = table.Column<int>(type: "int", nullable: false),
                    SapSozlesmeNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ProformaNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProformaTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BaslangicTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BitisTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ParaBirimi = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    FaturaMusteriNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    VadeGun = table.Column<int>(type: "int", nullable: true),
                    FaturadanOlustu = table.Column<bool>(type: "bit", nullable: false),
                    DogrulamaTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DogrulayanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GuncelleyenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sozlesmeler", x => x.SozlesmeID);
                    table.ForeignKey(
                        name: "FK_Sozlesmeler_TakipDosyalari_TakipDosyasiID",
                        column: x => x.TakipDosyasiID,
                        principalSchema: "ozem",
                        principalTable: "TakipDosyalari",
                        principalColumn: "TakipDosyasiID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TakipDosyasiKurumlari",
                schema: "ozem",
                columns: table => new
                {
                    TakipDosyasiKurumID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TakipDosyasiID = table.Column<int>(type: "int", nullable: false),
                    HospitalID = table.Column<int>(type: "int", nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TakipDosyasiKurumlari", x => x.TakipDosyasiKurumID);
                    table.ForeignKey(
                        name: "FK_TakipDosyasiKurumlari_Hospitals_HospitalID",
                        column: x => x.HospitalID,
                        principalSchema: "ozem",
                        principalTable: "Hospitals",
                        principalColumn: "HospitalID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TakipDosyasiKurumlari_TakipDosyalari_TakipDosyasiID",
                        column: x => x.TakipDosyasiID,
                        principalSchema: "ozem",
                        principalTable: "TakipDosyalari",
                        principalColumn: "TakipDosyasiID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SozlesmeKalemleri",
                schema: "ozem",
                columns: table => new
                {
                    SozlesmeKalemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SozlesmeID = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    BedelTuru = table.Column<int>(type: "int", nullable: false),
                    MalzemeKodu = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MalzemeAnahtar = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Tanim = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    HospitalID = table.Column<int>(type: "int", nullable: true),
                    CihazID = table.Column<int>(type: "int", nullable: true),
                    Miktar = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BirimTutar = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Siklik = table.Column<int>(type: "int", nullable: false),
                    BaslangicTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BitisTarihi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SozlesmeKalemleri", x => x.SozlesmeKalemID);
                    table.ForeignKey(
                        name: "FK_SozlesmeKalemleri_Cihazlar_CihazID",
                        column: x => x.CihazID,
                        principalSchema: "ozem",
                        principalTable: "Cihazlar",
                        principalColumn: "CihazID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SozlesmeKalemleri_Hospitals_HospitalID",
                        column: x => x.HospitalID,
                        principalSchema: "ozem",
                        principalTable: "Hospitals",
                        principalColumn: "HospitalID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SozlesmeKalemleri_Sozlesmeler_SozlesmeID",
                        column: x => x.SozlesmeID,
                        principalSchema: "ozem",
                        principalTable: "Sozlesmeler",
                        principalColumn: "SozlesmeID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BeklenenKalemKararlari",
                schema: "ozem",
                columns: table => new
                {
                    BeklenenKalemKararID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SozlesmeKalemID = table.Column<int>(type: "int", nullable: false),
                    Donem = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Karar = table.Column<int>(type: "int", nullable: false),
                    Notu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    KararVerenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    KararTarihi = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeklenenKalemKararlari", x => x.BeklenenKalemKararID);
                    table.ForeignKey(
                        name: "FK_BeklenenKalemKararlari_SozlesmeKalemleri_SozlesmeKalemID",
                        column: x => x.SozlesmeKalemID,
                        principalSchema: "ozem",
                        principalTable: "SozlesmeKalemleri",
                        principalColumn: "SozlesmeKalemID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BeklenenKalemKararlari_SozlesmeKalemID_Donem",
                schema: "ozem",
                table: "BeklenenKalemKararlari",
                columns: new[] { "SozlesmeKalemID", "Donem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cihazlar_TedarikciID_SeriAnahtar",
                schema: "ozem",
                table: "Cihazlar",
                columns: new[] { "TedarikciID", "SeriAnahtar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CihazYerlesimleri_BirimId",
                schema: "ozem",
                table: "CihazYerlesimleri",
                column: "BirimId");

            migrationBuilder.CreateIndex(
                name: "IX_CihazYerlesimleri_CihazID_BaslangicTarihi",
                schema: "ozem",
                table: "CihazYerlesimleri",
                columns: new[] { "CihazID", "BaslangicTarihi" });

            migrationBuilder.CreateIndex(
                name: "IX_CihazYerlesimleri_HospitalID",
                schema: "ozem",
                table: "CihazYerlesimleri",
                column: "HospitalID");

            migrationBuilder.CreateIndex(
                name: "IX_CihazYerlesimleri_TakipDosyasiID",
                schema: "ozem",
                table: "CihazYerlesimleri",
                column: "TakipDosyasiID");

            migrationBuilder.CreateIndex(
                name: "IX_FaturaKontrolDonemleri_TedarikciID_Donem",
                schema: "ozem",
                table: "FaturaKontrolDonemleri",
                columns: new[] { "TedarikciID", "Donem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GelenFaturalar_SapAnahtar",
                schema: "ozem",
                table: "GelenFaturalar",
                column: "SapAnahtar");

            migrationBuilder.CreateIndex(
                name: "IX_GelenFaturalar_TedarikciID_Donem",
                schema: "ozem",
                table: "GelenFaturalar",
                columns: new[] { "TedarikciID", "Donem" });

            migrationBuilder.CreateIndex(
                name: "IX_GelenFaturalar_TedarikciID_FaturaNo",
                schema: "ozem",
                table: "GelenFaturalar",
                columns: new[] { "TedarikciID", "FaturaNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GelenFaturaSatirlari_GelenFaturaID",
                schema: "ozem",
                table: "GelenFaturaSatirlari",
                column: "GelenFaturaID");

            migrationBuilder.CreateIndex(
                name: "IX_GelenFaturaSatirlari_SeriAnahtar",
                schema: "ozem",
                table: "GelenFaturaSatirlari",
                column: "SeriAnahtar");

            migrationBuilder.CreateIndex(
                name: "IX_SozlesmeKalemleri_CihazID",
                schema: "ozem",
                table: "SozlesmeKalemleri",
                column: "CihazID");

            migrationBuilder.CreateIndex(
                name: "IX_SozlesmeKalemleri_HospitalID",
                schema: "ozem",
                table: "SozlesmeKalemleri",
                column: "HospitalID");

            migrationBuilder.CreateIndex(
                name: "IX_SozlesmeKalemleri_MalzemeAnahtar",
                schema: "ozem",
                table: "SozlesmeKalemleri",
                column: "MalzemeAnahtar");

            migrationBuilder.CreateIndex(
                name: "IX_SozlesmeKalemleri_SozlesmeID_Sira",
                schema: "ozem",
                table: "SozlesmeKalemleri",
                columns: new[] { "SozlesmeID", "Sira" });

            migrationBuilder.CreateIndex(
                name: "IX_Sozlesmeler_SapSozlesmeNo",
                schema: "ozem",
                table: "Sozlesmeler",
                column: "SapSozlesmeNo");

            migrationBuilder.CreateIndex(
                name: "IX_Sozlesmeler_TakipDosyasiID",
                schema: "ozem",
                table: "Sozlesmeler",
                column: "TakipDosyasiID");

            migrationBuilder.CreateIndex(
                name: "IX_TakipDosyalari_KotaID",
                schema: "ozem",
                table: "TakipDosyalari",
                column: "KotaID");

            migrationBuilder.CreateIndex(
                name: "IX_TakipDosyalari_TedarikciID_Durum",
                schema: "ozem",
                table: "TakipDosyalari",
                columns: new[] { "TedarikciID", "Durum" });

            migrationBuilder.CreateIndex(
                name: "IX_TakipDosyasiKurumlari_HospitalID",
                schema: "ozem",
                table: "TakipDosyasiKurumlari",
                column: "HospitalID");

            migrationBuilder.CreateIndex(
                name: "IX_TakipDosyasiKurumlari_TakipDosyasiID_HospitalID",
                schema: "ozem",
                table: "TakipDosyasiKurumlari",
                columns: new[] { "TakipDosyasiID", "HospitalID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TedarikciMalzemeleri_TedarikciID_Anahtar",
                schema: "ozem",
                table: "TedarikciMalzemeleri",
                columns: new[] { "TedarikciID", "Anahtar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TedarikciMusteriNolari_HospitalID",
                schema: "ozem",
                table: "TedarikciMusteriNolari",
                column: "HospitalID");

            migrationBuilder.CreateIndex(
                name: "IX_TedarikciMusteriNolari_TedarikciID_Anahtar",
                schema: "ozem",
                table: "TedarikciMusteriNolari",
                columns: new[] { "TedarikciID", "Anahtar" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BeklenenKalemKararlari",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "CihazYerlesimleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "FaturaKontrolDonemleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "GelenFaturaSatirlari",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "TakipDosyasiKurumlari",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "TedarikciMalzemeleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "TedarikciMusteriNolari",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "SozlesmeKalemleri",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "GelenFaturalar",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "Cihazlar",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "Sozlesmeler",
                schema: "ozem");

            migrationBuilder.DropTable(
                name: "TakipDosyalari",
                schema: "ozem");
        }
    }
}
