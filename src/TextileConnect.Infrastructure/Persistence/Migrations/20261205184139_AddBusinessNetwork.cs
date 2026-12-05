using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace TextileConnect.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessNetwork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessConnections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BuyerBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    SupplierBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    RequestedByBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    BuyerBlocked = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SupplierBlocked = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    BuyerReadThroughId = table.Column<long>(type: "bigint", nullable: false),
                    SupplierReadThroughId = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessConnections_Businesses_BuyerBusinessId",
                        column: x => x.BuyerBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessConnections_Businesses_RequestedByBusinessId",
                        column: x => x.RequestedByBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessConnections_Businesses_SupplierBusinessId",
                        column: x => x.SupplierBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BusinessMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BusinessConnectionId = table.Column<long>(type: "bigint", nullable: false),
                    SenderBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    RequestKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    Body = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    Hidden = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessMessages_BusinessConnections_BusinessConnectionId",
                        column: x => x.BusinessConnectionId,
                        principalTable: "BusinessConnections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessMessages_Businesses_SenderBusinessId",
                        column: x => x.SenderBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BusinessMessageReports",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BusinessMessageId = table.Column<long>(type: "bigint", nullable: false),
                    ReporterBusinessId = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ReviewNote = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    ReviewedByUserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessMessageReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessMessageReports_BusinessMessages_BusinessMessageId",
                        column: x => x.BusinessMessageId,
                        principalTable: "BusinessMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessMessageReports_Businesses_ReporterBusinessId",
                        column: x => x.ReporterBusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessConnections_BuyerBusinessId_SupplierBusinessId",
                table: "BusinessConnections",
                columns: new[] { "BuyerBusinessId", "SupplierBusinessId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessConnections_RequestedByBusinessId",
                table: "BusinessConnections",
                column: "RequestedByBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessConnections_SupplierBusinessId",
                table: "BusinessConnections",
                column: "SupplierBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessageReports_BusinessMessageId_ReporterBusinessId",
                table: "BusinessMessageReports",
                columns: new[] { "BusinessMessageId", "ReporterBusinessId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessageReports_ReporterBusinessId",
                table: "BusinessMessageReports",
                column: "ReporterBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessageReports_Status_Id",
                table: "BusinessMessageReports",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessages_BusinessConnectionId_Id",
                table: "BusinessMessages",
                columns: new[] { "BusinessConnectionId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessages_BusinessConnectionId_SenderBusinessId_Reque~",
                table: "BusinessMessages",
                columns: new[] { "BusinessConnectionId", "SenderBusinessId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessMessages_SenderBusinessId",
                table: "BusinessMessages",
                column: "SenderBusinessId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessMessageReports");

            migrationBuilder.DropTable(
                name: "BusinessMessages");

            migrationBuilder.DropTable(
                name: "BusinessConnections");
        }
    }
}
