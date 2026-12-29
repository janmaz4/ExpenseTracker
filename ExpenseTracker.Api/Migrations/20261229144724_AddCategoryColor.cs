using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Category",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Existing categories get the default colors in order, separately for each user.
            migrationBuilder.Sql("""
                UPDATE "Category" c SET "Color" = p.colors[(o.n - 1) % 12 + 1]
                FROM (SELECT "Id", row_number() OVER (PARTITION BY "UserId" ORDER BY "Id") AS n FROM "Category") o,
                     (SELECT ARRAY['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17',
                                   '#6a4ce2', '#ec4647', '#8a5a2b', '#5b6b7f', '#8bb800', '#0e3d7e'] AS colors) p
                WHERE o."Id" = c."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "Category");
        }
    }
}
