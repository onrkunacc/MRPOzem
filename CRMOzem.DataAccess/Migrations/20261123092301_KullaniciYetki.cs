using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class KullaniciYetki : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KullaniciSayfaYetkileri",
                schema: "ozem",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SayfaAnahtari = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Izin = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KullaniciSayfaYetkileri", x => x.ID);
                    table.ForeignKey(
                        name: "FK_KullaniciSayfaYetkileri_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KullaniciSayfaYetkileri_UserId_SayfaAnahtari",
                schema: "ozem",
                table: "KullaniciSayfaYetkileri",
                columns: new[] { "UserId", "SayfaAnahtari" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KullaniciSayfaYetkileri",
                schema: "ozem");
        }
    }
}
