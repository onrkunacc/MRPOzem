using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMOzem.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class LojistikTestGrup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AnaTestID",
                schema: "ozem",
                table: "Tests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tests_AnaTestID",
                schema: "ozem",
                table: "Tests",
                column: "AnaTestID");

            migrationBuilder.AddForeignKey(
                name: "FK_Tests_Tests_AnaTestID",
                schema: "ozem",
                table: "Tests",
                column: "AnaTestID",
                principalSchema: "ozem",
                principalTable: "Tests",
                principalColumn: "TestID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tests_Tests_AnaTestID",
                schema: "ozem",
                table: "Tests");

            migrationBuilder.DropIndex(
                name: "IX_Tests_AnaTestID",
                schema: "ozem",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "AnaTestID",
                schema: "ozem",
                table: "Tests");
        }
    }
}
