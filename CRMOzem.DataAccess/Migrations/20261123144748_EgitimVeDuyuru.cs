using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class EgitimVeDuyuru : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DosyaAdi",
                schema: "ozem",
                table: "Trainings",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DosyaKey",
                schema: "ozem",
                table: "Trainings",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Egitmen",
                schema: "ozem",
                table: "Trainings",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SonTarih",
                schema: "ozem",
                table: "Trainings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SureDakika",
                schema: "ozem",
                table: "Trainings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tur",
                schema: "ozem",
                table: "Trainings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Online");

            migrationBuilder.AddColumn<string>(
                name: "Yer",
                schema: "ozem",
                table: "Trainings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "YoklamaIsaretleyen",
                schema: "ozem",
                table: "TrainingParticipations",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "YoklamaKatildi",
                schema: "ozem",
                table: "TrainingParticipations",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Duyurular",
                schema: "ozem",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Baslik = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Icerik = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Onemli = table.Column<bool>(type: "bit", nullable: false),
                    HedefRol = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    YayinBaslangic = table.Column<DateTime>(type: "datetime2", nullable: false),
                    YayinBitis = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OlusturanUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    OlusturmaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Duyurular", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Duyurular_YayinBaslangic_YayinBitis",
                schema: "ozem",
                table: "Duyurular",
                columns: new[] { "YayinBaslangic", "YayinBitis" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Duyurular",
                schema: "ozem");

            migrationBuilder.DropColumn(
                name: "DosyaAdi",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "DosyaKey",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "Egitmen",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "SonTarih",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "SureDakika",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "Tur",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "Yer",
                schema: "ozem",
                table: "Trainings");

            migrationBuilder.DropColumn(
                name: "YoklamaIsaretleyen",
                schema: "ozem",
                table: "TrainingParticipations");

            migrationBuilder.DropColumn(
                name: "YoklamaKatildi",
                schema: "ozem",
                table: "TrainingParticipations");
        }
    }
}
