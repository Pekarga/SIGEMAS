using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Journal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Journal",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false),
                    HorodatageUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Utilisateur = table.Column<string>(type: "TEXT", nullable: false),
                    Poste = table.Column<string>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    TypeObjet = table.Column<string>(type: "TEXT", nullable: false),
                    IdObjet = table.Column<string>(type: "TEXT", nullable: false),
                    CodeEpn = table.Column<string>(type: "TEXT", nullable: true),
                    AncienneValeur = table.Column<string>(type: "TEXT", nullable: true),
                    NouvelleValeur = table.Column<string>(type: "TEXT", nullable: true),
                    EmpreintePrecedente = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Empreinte = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Journal", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Journal_CodeEpn_HorodatageUtc",
                table: "Journal",
                columns: new[] { "CodeEpn", "HorodatageUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Journal");
        }
    }
}
