using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "Category",
                type: "integer",
                nullable: true);

            // Categories used to be shared: give every user their own copy and point transactions to it.
            migrationBuilder.Sql("""
                INSERT INTO "Category" ("Name", "UserId")
                SELECT DISTINCT c."Name", u."Id" FROM "Category" c CROSS JOIN "Users" u;

                UPDATE "Transactions" t SET "CategoryId" = (
                    SELECT own."Id" FROM "Category" shared
                    JOIN "Category" own ON own."Name" = shared."Name" AND own."UserId" = t."UserId"
                    WHERE shared."Id" = t."CategoryId")
                WHERE t."CategoryId" IS NOT NULL;

                DELETE FROM "Category" WHERE "UserId" IS NULL;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "UserId",
                table: "Category",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Category_UserId",
                table: "Category",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Category_Users_UserId",
                table: "Category",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Category_Users_UserId",
                table: "Category");

            migrationBuilder.DropIndex(
                name: "IX_Category_UserId",
                table: "Category");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Category");
        }
    }
}
