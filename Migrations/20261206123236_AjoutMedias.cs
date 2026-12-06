using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agent24.Migrations
{
    /// <inheritdoc />
    public partial class AjoutMedias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DureeSecondes",
                table: "Messages",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MediaChemin",
                table: "Messages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MediaMime",
                table: "Messages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TypeContenu",
                table: "Messages",
                type: "TEXT",
                nullable: false,
                defaultValue: "Texte");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DureeSecondes",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "MediaChemin",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "MediaMime",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "TypeContenu",
                table: "Messages");
        }
    }
}
