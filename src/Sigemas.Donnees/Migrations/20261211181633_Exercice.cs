using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Exercice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Agents_Campagnes_CampagneId",
                table: "Agents");

            migrationBuilder.DropForeignKey(
                name: "FK_CommentairesAlerte_Campagnes_CampagneId",
                table: "CommentairesAlerte");

            migrationBuilder.DropForeignKey(
                name: "FK_Epns_Campagnes_CampagneId",
                table: "Epns");

            migrationBuilder.DropForeignKey(
                name: "FK_LignesBudget_Campagnes_CampagneId",
                table: "LignesBudget");

            migrationBuilder.DropForeignKey(
                name: "FK_Mouvements_Campagnes_CampagneId",
                table: "Mouvements");

            migrationBuilder.DropForeignKey(
                name: "FK_Pieces_Campagnes_CampagneId",
                table: "Pieces");

            migrationBuilder.DropForeignKey(
                name: "FK_VersionsFiche_Campagnes_CampagneId",
                table: "VersionsFiche");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "VersionsFiche",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_VersionsFiche_CampagneId_EpnId_Numero",
                table: "VersionsFiche",
                newName: "IX_VersionsFiche_ExerciceId_EpnId_Numero");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "Pieces",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_Pieces_CampagneId",
                table: "Pieces",
                newName: "IX_Pieces_ExerciceId");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "Mouvements",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_Mouvements_CampagneId_EpnId",
                table: "Mouvements",
                newName: "IX_Mouvements_ExerciceId_EpnId");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "LignesBudget",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_LignesBudget_CampagneId_EpnId_Code_Population",
                table: "LignesBudget",
                newName: "IX_LignesBudget_ExerciceId_EpnId_Code_Population");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "Epns",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_Epns_CampagneId_Code",
                table: "Epns",
                newName: "IX_Epns_ExerciceId_Code");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "CommentairesAlerte",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_CommentairesAlerte_CampagneId_EpnId_Code_Cle",
                table: "CommentairesAlerte",
                newName: "IX_CommentairesAlerte_ExerciceId_EpnId_Code_Cle");

            migrationBuilder.RenameColumn(
                name: "CampagneId",
                table: "Agents",
                newName: "ExerciceId");

            migrationBuilder.RenameIndex(
                name: "IX_Agents_CampagneId",
                table: "Agents",
                newName: "IX_Agents_ExerciceId");

            migrationBuilder.RenameTable(name: "Campagnes", newName: "Exercices");
            migrationBuilder.RenameIndex(name: "IX_Campagnes_ExerciceN1", table: "Exercices", newName: "IX_Exercices_ExerciceN1");
            migrationBuilder.Sql("UPDATE Exercices SET Statut = 'Ouvert' WHERE Statut = 'Ouverte'");
            migrationBuilder.Sql("UPDATE Exercices SET Statut = 'Clos' WHERE Statut = 'Cloturee'");

            

            migrationBuilder.AddForeignKey(
                name: "FK_Agents_Exercices_ExerciceId",
                table: "Agents",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CommentairesAlerte_Exercices_ExerciceId",
                table: "CommentairesAlerte",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Epns_Exercices_ExerciceId",
                table: "Epns",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LignesBudget_Exercices_ExerciceId",
                table: "LignesBudget",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Mouvements_Exercices_ExerciceId",
                table: "Mouvements",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Pieces_Exercices_ExerciceId",
                table: "Pieces",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VersionsFiche_Exercices_ExerciceId",
                table: "VersionsFiche",
                column: "ExerciceId",
                principalTable: "Exercices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Agents_Exercices_ExerciceId",
                table: "Agents");

            migrationBuilder.DropForeignKey(
                name: "FK_CommentairesAlerte_Exercices_ExerciceId",
                table: "CommentairesAlerte");

            migrationBuilder.DropForeignKey(
                name: "FK_Epns_Exercices_ExerciceId",
                table: "Epns");

            migrationBuilder.DropForeignKey(
                name: "FK_LignesBudget_Exercices_ExerciceId",
                table: "LignesBudget");

            migrationBuilder.DropForeignKey(
                name: "FK_Mouvements_Exercices_ExerciceId",
                table: "Mouvements");

            migrationBuilder.DropForeignKey(
                name: "FK_Pieces_Exercices_ExerciceId",
                table: "Pieces");

            migrationBuilder.DropForeignKey(
                name: "FK_VersionsFiche_Exercices_ExerciceId",
                table: "VersionsFiche");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "VersionsFiche",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_VersionsFiche_ExerciceId_EpnId_Numero",
                table: "VersionsFiche",
                newName: "IX_VersionsFiche_CampagneId_EpnId_Numero");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "Pieces",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_Pieces_ExerciceId",
                table: "Pieces",
                newName: "IX_Pieces_CampagneId");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "Mouvements",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_Mouvements_ExerciceId_EpnId",
                table: "Mouvements",
                newName: "IX_Mouvements_CampagneId_EpnId");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "LignesBudget",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_LignesBudget_ExerciceId_EpnId_Code_Population",
                table: "LignesBudget",
                newName: "IX_LignesBudget_CampagneId_EpnId_Code_Population");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "Epns",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_Epns_ExerciceId_Code",
                table: "Epns",
                newName: "IX_Epns_CampagneId_Code");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "CommentairesAlerte",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_CommentairesAlerte_ExerciceId_EpnId_Code_Cle",
                table: "CommentairesAlerte",
                newName: "IX_CommentairesAlerte_CampagneId_EpnId_Code_Cle");

            migrationBuilder.RenameColumn(
                name: "ExerciceId",
                table: "Agents",
                newName: "CampagneId");

            migrationBuilder.RenameIndex(
                name: "IX_Agents_ExerciceId",
                table: "Agents",
                newName: "IX_Agents_CampagneId");

            migrationBuilder.Sql("UPDATE Exercices SET Statut = 'Ouverte' WHERE Statut = 'Ouvert'");
            migrationBuilder.Sql("UPDATE Exercices SET Statut = 'Cloturee' WHERE Statut = 'Clos'");
            migrationBuilder.RenameIndex(name: "IX_Exercices_ExerciceN1", table: "Exercices", newName: "IX_Campagnes_ExerciceN1");
            migrationBuilder.RenameTable(name: "Exercices", newName: "Campagnes");

            

            migrationBuilder.AddForeignKey(
                name: "FK_Agents_Campagnes_CampagneId",
                table: "Agents",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CommentairesAlerte_Campagnes_CampagneId",
                table: "CommentairesAlerte",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Epns_Campagnes_CampagneId",
                table: "Epns",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LignesBudget_Campagnes_CampagneId",
                table: "LignesBudget",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Mouvements_Campagnes_CampagneId",
                table: "Mouvements",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Pieces_Campagnes_CampagneId",
                table: "Pieces",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VersionsFiche_Campagnes_CampagneId",
                table: "VersionsFiche",
                column: "CampagneId",
                principalTable: "Campagnes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
