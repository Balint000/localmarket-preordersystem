using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace localmarket_preordersystem.Infrastructure.Persistence.Migrations
{
    public partial class AddMarketLayout : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Layout",
                table: "Markets",
                type: "jsonb",
                nullable: false,
                defaultValue: "{\"columns\":12,\"rows\":8,\"stalls\":[]}");

            migrationBuilder.Sql(@"
UPDATE ""Producers"" p SET ""StallNumber"" = 0
WHERE p.""StallNumber"" > 0 AND EXISTS (
    SELECT 1 FROM ""Producers"" o
    WHERE o.""MarketId"" = p.""MarketId"" AND o.""StallNumber"" = p.""StallNumber"" AND o.""Id"" < p.""Id"");");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Layout", table: "Markets");
        }
    }
}
