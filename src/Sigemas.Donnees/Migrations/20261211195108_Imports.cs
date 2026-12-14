using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Imports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FichierImporteId",
                table: "Mouvements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FichiersImportes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    NomFichier = table.Column<string>(type: "TEXT", nullable: false),
                    Empreinte = table.Column<string>(type: "TEXT", nullable: false),
                    Contenu = table.Column<byte[]>(type: "BLOB", nullable: false),
                    Le = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Utilisateur = table.Column<string>(type: "TEXT", nullable: false),
                    Lignes = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichiersImportes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FichiersImportes_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FichiersImportes_Exercices_ExerciceId",
                        column: x => x.ExerciceId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Mouvements_FichierImporteId",
                table: "Mouvements",
                column: "FichierImporteId");

            migrationBuilder.CreateIndex(
                name: "IX_FichiersImportes_EpnId",
                table: "FichiersImportes",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_FichiersImportes_ExerciceId_EpnId_Type_Empreinte",
                table: "FichiersImportes",
                columns: new[] { "ExerciceId", "EpnId", "Type", "Empreinte" });

            migrationBuilder.AddForeignKey(
                name: "FK_Mouvements_FichiersImportes_FichierImporteId",
                table: "Mouvements",
                column: "FichierImporteId",
                principalTable: "FichiersImportes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Mouvements_FichiersImportes_FichierImporteId",
                table: "Mouvements");

            migrationBuilder.DropTable(
                name: "FichiersImportes");

            migrationBuilder.DropIndex(
                name: "IX_Mouvements_FichierImporteId",
                table: "Mouvements");

            migrationBuilder.DropColumn(
                name: "FichierImporteId",
                table: "Mouvements");
        }
    }
}
