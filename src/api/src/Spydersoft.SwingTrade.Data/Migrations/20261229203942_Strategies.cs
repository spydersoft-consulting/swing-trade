using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Spydersoft.SwingTrade.Data.Migrations
{
    /// <inheritdoc />
    public partial class Strategies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StrategyId",
                table: "Trades",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StrategyId",
                table: "JournalNotes",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Strategies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Key = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    MaxOpenPositions = table.Column<int>(type: "integer", nullable: true),
                    EnforceCash = table.Column<bool>(type: "boolean", nullable: false),
                    StartingCapital = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    StopLookback = table.Column<int>(type: "integer", nullable: false),
                    TargetLookback = table.Column<int>(type: "integer", nullable: true),
                    TargetRMultiple = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Strategies", x => x.Id);
                });

            // The default strategy takes today's limits, and all existing history moves to it.
            migrationBuilder.Sql("""
                INSERT INTO "Strategies" ("Key", "Name", "Description", "Active", "IsDefault", "MaxOpenPositions", "EnforceCash", "StartingCapital", "StopLookback", "TargetLookback")
                SELECT 'A', 'Current rules', 'Stop at the lowest close and target at the highest close of the last 20 bars.', TRUE, TRUE,
                    COALESCE((SELECT "MaxOpenPositions" FROM "Settings" LIMIT 1), 3), TRUE,
                    COALESCE((SELECT "StartingCapital" FROM "Settings" LIMIT 1), 2000), 20, 20;
                UPDATE "Trades" SET "StrategyId" = (SELECT "Id" FROM "Strategies" WHERE "Key" = 'A');
                UPDATE "JournalNotes" SET "StrategyId" = (SELECT "Id" FROM "Strategies" WHERE "Key" = 'A');
                """);

            migrationBuilder.DropColumn(
                name: "MaxOpenPositions",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "StartingCapital",
                table: "Settings");

            migrationBuilder.CreateIndex(
                name: "IX_Trades_StrategyId",
                table: "Trades",
                column: "StrategyId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalNotes_StrategyId",
                table: "JournalNotes",
                column: "StrategyId");

            migrationBuilder.CreateIndex(
                name: "IX_Strategies_Key",
                table: "Strategies",
                column: "Key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalNotes_Strategies_StrategyId",
                table: "JournalNotes",
                column: "StrategyId",
                principalTable: "Strategies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Trades_Strategies_StrategyId",
                table: "Trades",
                column: "StrategyId",
                principalTable: "Strategies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JournalNotes_Strategies_StrategyId",
                table: "JournalNotes");

            migrationBuilder.DropForeignKey(
                name: "FK_Trades_Strategies_StrategyId",
                table: "Trades");

            migrationBuilder.DropIndex(
                name: "IX_Trades_StrategyId",
                table: "Trades");

            migrationBuilder.DropIndex(
                name: "IX_JournalNotes_StrategyId",
                table: "JournalNotes");

            migrationBuilder.DropColumn(
                name: "StrategyId",
                table: "Trades");

            migrationBuilder.DropColumn(
                name: "StrategyId",
                table: "JournalNotes");

            migrationBuilder.AddColumn<int>(
                name: "MaxOpenPositions",
                table: "Settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "StartingCapital",
                table: "Settings",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("""
                UPDATE "Settings" SET
                    "StartingCapital" = d."StartingCapital",
                    "MaxOpenPositions" = COALESCE(d."MaxOpenPositions", 3)
                FROM "Strategies" d WHERE d."IsDefault";
                """);

            migrationBuilder.DropTable(
                name: "Strategies");
        }
    }
}
