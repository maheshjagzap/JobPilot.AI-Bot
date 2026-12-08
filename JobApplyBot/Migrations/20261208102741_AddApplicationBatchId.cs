using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobApplyBot.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationBatchId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatchId",
                table: "Applications",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Applications_BatchId",
                table: "Applications",
                column: "BatchId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Applications_BatchId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "BatchId",
                table: "Applications");
        }
    }
}
