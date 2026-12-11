using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Campagnes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceN1 = table.Column<int>(type: "INTEGER", nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Parametres = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campagnes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Comptes",
                columns: table => new
                {
                    Code = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Population = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", nullable: false),
                    Rubrique = table.Column<string>(type: "TEXT", nullable: false),
                    Ordre = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Comptes", x => new { x.Code, x.Population });
                });

            migrationBuilder.CreateTable(
                name: "Sections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Programmes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SectionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Programmes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Programmes_Sections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Epns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    Sigle = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Nom = table.Column<string>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    SectionId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProgrammeId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChargeEtude = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Epns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Epns_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Epns_Programmes_ProgrammeId",
                        column: x => x.ProgrammeId,
                        principalTable: "Programmes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Epns_Sections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Agents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Matricule = table.Column<string>(type: "TEXT", nullable: false),
                    Nom = table.Column<string>(type: "TEXT", nullable: false),
                    Emploi = table.Column<string>(type: "TEXT", nullable: true),
                    Categorie = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Indice = table.Column<int>(type: "INTEGER", nullable: false),
                    SoldeBase = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Its = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    BrutImposable = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Indemnites = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Agents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Agents_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Agents_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LignesBudget",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Population = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Vote = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Actuel = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Execution = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Demande = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Ajustement = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Observation = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesBudget", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesBudget_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesBudget_Comptes_Code_Population",
                        columns: x => new { x.Code, x.Population },
                        principalTable: "Comptes",
                        principalColumns: new[] { "Code", "Population" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesBudget_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Mouvements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    AgentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Sens = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    DonneesJson = table.Column<string>(type: "TEXT", nullable: false),
                    CreeLe = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mouvements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Mouvements_Agents_AgentId",
                        column: x => x.AgentId,
                        principalTable: "Agents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Mouvements_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Mouvements_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Pieces",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CampagneId = table.Column<int>(type: "INTEGER", nullable: false),
                    MouvementId = table.Column<int>(type: "INTEGER", nullable: false),
                    NomFichier = table.Column<string>(type: "TEXT", maxLength: 260, nullable: false),
                    Contenu = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pieces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pieces_Campagnes_CampagneId",
                        column: x => x.CampagneId,
                        principalTable: "Campagnes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pieces_Mouvements_MouvementId",
                        column: x => x.MouvementId,
                        principalTable: "Mouvements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Agents_CampagneId",
                table: "Agents",
                column: "CampagneId");

            migrationBuilder.CreateIndex(
                name: "IX_Agents_EpnId_Matricule",
                table: "Agents",
                columns: new[] { "EpnId", "Matricule" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Campagnes_ExerciceN1",
                table: "Campagnes",
                column: "ExerciceN1",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Epns_CampagneId_Code",
                table: "Epns",
                columns: new[] { "CampagneId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Epns_ProgrammeId",
                table: "Epns",
                column: "ProgrammeId");

            migrationBuilder.CreateIndex(
                name: "IX_Epns_SectionId",
                table: "Epns",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesBudget_CampagneId_EpnId_Code_Population",
                table: "LignesBudget",
                columns: new[] { "CampagneId", "EpnId", "Code", "Population" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LignesBudget_Code_Population",
                table: "LignesBudget",
                columns: new[] { "Code", "Population" });

            migrationBuilder.CreateIndex(
                name: "IX_LignesBudget_EpnId",
                table: "LignesBudget",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_Mouvements_AgentId",
                table: "Mouvements",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_Mouvements_CampagneId_EpnId",
                table: "Mouvements",
                columns: new[] { "CampagneId", "EpnId" });

            migrationBuilder.CreateIndex(
                name: "IX_Mouvements_EpnId",
                table: "Mouvements",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_Pieces_CampagneId",
                table: "Pieces",
                column: "CampagneId");

            migrationBuilder.CreateIndex(
                name: "IX_Pieces_MouvementId",
                table: "Pieces",
                column: "MouvementId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Programmes_SectionId",
                table: "Programmes",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_Sections_Code",
                table: "Sections",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesBudget");

            migrationBuilder.DropTable(
                name: "Pieces");

            migrationBuilder.DropTable(
                name: "Comptes");

            migrationBuilder.DropTable(
                name: "Mouvements");

            migrationBuilder.DropTable(
                name: "Agents");

            migrationBuilder.DropTable(
                name: "Epns");

            migrationBuilder.DropTable(
                name: "Campagnes");

            migrationBuilder.DropTable(
                name: "Programmes");

            migrationBuilder.DropTable(
                name: "Sections");
        }
    }
}
