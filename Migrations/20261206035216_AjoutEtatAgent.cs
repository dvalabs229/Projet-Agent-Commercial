using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agent24.Migrations
{
    /// <inheritdoc />
    public partial class AjoutEtatAgent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EnvoyeParCommercant",
                table: "Messages",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EstMessageAttente",
                table: "Messages",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AttenteResponsable",
                table: "Conversations",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AgentEnPause",
                table: "Commerces",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnvoyeParCommercant",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "EstMessageAttente",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "AttenteResponsable",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "AgentEnPause",
                table: "Commerces");
        }
    }
}
