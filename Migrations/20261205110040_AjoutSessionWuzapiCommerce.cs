using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agent24.Migrations
{
    /// <inheritdoc />
    public partial class AjoutSessionWuzapiCommerce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NomSessionWuzapi",
                table: "Commerces",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenWuzapi",
                table: "Commerces",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Commerces_NomSessionWuzapi",
                table: "Commerces",
                column: "NomSessionWuzapi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Commerces_TokenWuzapi",
                table: "Commerces",
                column: "TokenWuzapi",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Commerces_NomSessionWuzapi",
                table: "Commerces");

            migrationBuilder.DropIndex(
                name: "IX_Commerces_TokenWuzapi",
                table: "Commerces");

            migrationBuilder.DropColumn(
                name: "NomSessionWuzapi",
                table: "Commerces");

            migrationBuilder.DropColumn(
                name: "TokenWuzapi",
                table: "Commerces");
        }
    }
}
