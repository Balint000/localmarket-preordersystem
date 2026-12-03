using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace localmarket_preordersystem.Infrastructure.Persistence.Migrations
{
    public partial class StockPrecision : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductStocks_Quantity",
                table: "ProductStocks");

            migrationBuilder.AlterColumn<decimal>(
                name: "UnitPrice",
                table: "ProductStocks",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "ReservedQuantity",
                table: "ProductStocks",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "ProductStocks",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductStocks_Quantity",
                table: "ProductStocks",
                sql: "\"Quantity\" >= 0");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductStocks_Quantity",
                table: "ProductStocks");

            migrationBuilder.AlterColumn<decimal>(
                name: "UnitPrice",
                table: "ProductStocks",
                type: "numeric(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,2)",
                oldPrecision: 12,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "ReservedQuantity",
                table: "ProductStocks",
                type: "numeric(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,3)",
                oldPrecision: 12,
                oldScale: 3);

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "ProductStocks",
                type: "numeric(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,3)",
                oldPrecision: 12,
                oldScale: 3);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductStocks_Quantity",
                table: "ProductStocks",
                sql: "\"Quantity\" > 0");
        }
    }
}
