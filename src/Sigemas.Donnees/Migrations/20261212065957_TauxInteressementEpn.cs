using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class TauxInteressementEpn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TauxInteressement",
                table: "Epns",
                type: "TEXT",
                precision: 18,
                scale: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TauxInteressement",
                table: "Epns");
        }
    }
}
