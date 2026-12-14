using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sigemas.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class DeuxProfils : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Deux profils seulement (ABDEL, 12/12) : l'ancien administrateur devient chef d'équipe.
            migrationBuilder.Sql("UPDATE Utilisateurs SET Profil = 'ChefEquipe' WHERE Profil = 'Administrateur';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
