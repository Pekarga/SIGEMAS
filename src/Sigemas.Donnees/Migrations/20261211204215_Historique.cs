using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Historique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FichesFigees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    CodeEpn = table.Column<string>(type: "TEXT", nullable: false),
                    Sigle = table.Column<string>(type: "TEXT", nullable: false),
                    CodeSection = table.Column<string>(type: "TEXT", nullable: false),
                    LibelleSection = table.Column<string>(type: "TEXT", nullable: false),
                    LignesJson = table.Column<string>(type: "TEXT", nullable: false),
                    FigeeLe = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichesFigees", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FichesFigees_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FichesFigees_Exercices_ExerciceId",
                        column: x => x.ExerciceId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FichesFigees_EpnId",
                table: "FichesFigees",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_FichesFigees_ExerciceId_EpnId",
                table: "FichesFigees",
                columns: new[] { "ExerciceId", "EpnId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FichesFigees");
        }
    }
}
