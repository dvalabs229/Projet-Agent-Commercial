using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agent24.Migrations
{
    /// <inheritdoc />
    public partial class LierCompteCommerce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CommerceId",
                table: "AspNetUsers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Compte créé avant l'étape 11a : on le rattache au commerce de la v1, sinon la clé étrangère
            // refuse la copie de la table pendant la reconstruction SQLite.
            migrationBuilder.Sql(
                "UPDATE \"AspNetUsers\" SET \"CommerceId\" = (SELECT MIN(\"Id\") FROM \"Commerces\") " +
                "WHERE \"Id\" = (SELECT \"Id\" FROM \"AspNetUsers\" ORDER BY rowid LIMIT 1);");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_CommerceId",
                table: "AspNetUsers",
                column: "CommerceId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Commerces_CommerceId",
                table: "AspNetUsers",
                column: "CommerceId",
                principalTable: "Commerces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Commerces_CommerceId",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_CommerceId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CommerceId",
                table: "AspNetUsers");
        }
    }
}
