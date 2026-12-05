using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TextileConnect.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessKindsAndBuyerDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BusinessKind",
                table: "Businesses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "BuyerDirectoryListed",
                table: "Businesses",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BusinessKind",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "BuyerDirectoryListed",
                table: "Businesses");
        }
    }
}
