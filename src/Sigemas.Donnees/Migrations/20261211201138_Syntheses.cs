using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Syntheses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PriseEnCompte",
                table: "ComplementsFiche",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Cadrages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExerciceId = table.Column<int>(type: "INTEGER", nullable: false),
                    CadrageTransmis = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    MesuresNouvelles = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    TransfertsSolde = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    MesuresAdditionnelles = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    SortiesCarriere = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cadrages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cadrages_Exercices_ExerciceId",
                        column: x => x.ExerciceId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cadrages_ExerciceId",
                table: "Cadrages",
                column: "ExerciceId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cadrages");

            migrationBuilder.DropColumn(
                name: "PriseEnCompte",
                table: "ComplementsFiche");
        }
    }
}
