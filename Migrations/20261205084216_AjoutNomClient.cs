using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agent24.Migrations
{
    /// <inheritdoc />
    public partial class AjoutNomClient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NomClient",
                table: "Conversations",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NomClient",
                table: "Conversations");
        }
    }
}
