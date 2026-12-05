using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace TextileConnect.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSamplingAndSavedSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SampleRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BuyerBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    SupplierBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    ProductId = table.Column<long>(type: "bigint", nullable: false),
                    RequestKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    ProductTitle = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SampleRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SampleRequests_Businesses_BuyerBusinessId",
                        column: x => x.BuyerBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SampleRequests_Businesses_SupplierBusinessId",
                        column: x => x.SupplierBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SampleRequests_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SavedCatalogueSearches",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BusinessId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    FiltersJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedCatalogueSearches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavedCatalogueSearches_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SampleRequestEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    SampleRequestId = table.Column<long>(type: "bigint", nullable: false),
                    ActorBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    TrackingReference = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SampleRequestEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SampleRequestEvents_Businesses_ActorBusinessId",
                        column: x => x.ActorBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SampleRequestEvents_SampleRequests_SampleRequestId",
                        column: x => x.SampleRequestId,
                        principalTable: "SampleRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequestEvents_ActorBusinessId",
                table: "SampleRequestEvents",
                column: "ActorBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequestEvents_SampleRequestId_Id",
                table: "SampleRequestEvents",
                columns: new[] { "SampleRequestId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequests_BuyerBusinessId_RequestKey",
                table: "SampleRequests",
                columns: new[] { "BuyerBusinessId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequests_BuyerBusinessId_UpdatedAtUtc",
                table: "SampleRequests",
                columns: new[] { "BuyerBusinessId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequests_ProductId",
                table: "SampleRequests",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SampleRequests_SupplierBusinessId_UpdatedAtUtc",
                table: "SampleRequests",
                columns: new[] { "SupplierBusinessId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedCatalogueSearches_BusinessId_UserId_UpdatedAtUtc",
                table: "SavedCatalogueSearches",
                columns: new[] { "BusinessId", "UserId", "UpdatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SampleRequestEvents");

            migrationBuilder.DropTable(
                name: "SavedCatalogueSearches");

            migrationBuilder.DropTable(
                name: "SampleRequests");
        }
    }
}
