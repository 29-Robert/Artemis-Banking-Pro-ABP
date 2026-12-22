using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtemisBankingPro.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestrictCardConsumptionDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CreditCardConsumptions_CreditCards_CreditCardId",
                table: "CreditCardConsumptions");

            migrationBuilder.AddForeignKey(
                name: "FK_CreditCardConsumptions_CreditCards_CreditCardId",
                table: "CreditCardConsumptions",
                column: "CreditCardId",
                principalTable: "CreditCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CreditCardConsumptions_CreditCards_CreditCardId",
                table: "CreditCardConsumptions");

            migrationBuilder.AddForeignKey(
                name: "FK_CreditCardConsumptions_CreditCards_CreditCardId",
                table: "CreditCardConsumptions",
                column: "CreditCardId",
                principalTable: "CreditCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
