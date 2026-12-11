using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class ComplementsFiche : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ComplementsFiche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Evenements = table.Column<string>(type: "TEXT", nullable: true),
                    Commentaire = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComplementsFiche", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComplementsFiche_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ComplementsFiche_Exercices_ExerciceId",
                        column: x => x.ExerciceId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExecutionsAnterieures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceId = table.Column<int>(type: "INTEGER", nullable: false),
                    EpnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Annee = table.Column<int>(type: "INTEGER", nullable: false),
                    BudgetFinal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    Execution = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExecutionsAnterieures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExecutionsAnterieures_Epns_EpnId",
                        column: x => x.EpnId,
                        principalTable: "Epns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExecutionsAnterieures_Exercices_ExerciceId",
                        column: x => x.ExerciceId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComplementsFiche_EpnId",
                table: "ComplementsFiche",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_ComplementsFiche_ExerciceId_EpnId",
                table: "ComplementsFiche",
                columns: new[] { "ExerciceId", "EpnId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExecutionsAnterieures_EpnId",
                table: "ExecutionsAnterieures",
                column: "EpnId");

            migrationBuilder.CreateIndex(
                name: "IX_ExecutionsAnterieures_ExerciceId_EpnId_Annee",
                table: "ExecutionsAnterieures",
                columns: new[] { "ExerciceId", "EpnId", "Annee" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComplementsFiche");

            migrationBuilder.DropTable(
                name: "ExecutionsAnterieures");
        }
    }
}
