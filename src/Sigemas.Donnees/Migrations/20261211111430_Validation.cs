using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Validation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommentairesAlerte",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Cle = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Texte = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Auteur = table.Column<int>(type: "INTEGER", nullable: false),
                    Le = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommentairesAlerte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommentairesAlerte_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommentairesAlerte_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VersionsFiche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ValideePar = table.Column<int>(type: "INTEGER", nullable: false),
                    ValideeLe = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ParametresJson = table.Column<string>(type: "TEXT", nullable: false),
                    FicheJson = table.Column<string>(type: "TEXT", nullable: false),
                    MotifReouverture = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VersionsFiche", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VersionsFiche_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VersionsFiche_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommentairesAlerte_CampagneId_EpnId_Code_Cle",
                table: "CommentairesAlerte",
                columns: new[] { "CampagneId", "EpnId", "Code", "Cle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommentairesAlerte_EpnId",
                table: "CommentairesAlerte",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_VersionsFiche_CampagneId_EpnId_Numero",
                table: "VersionsFiche",
                columns: new[] { "CampagneId", "EpnId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VersionsFiche_EpnId",
                table: "VersionsFiche",
                column: "EpnId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommentairesAlerte");

            migrationBuilder.DropTable(
                name: "VersionsFiche");
        }
    }
}
