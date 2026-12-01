using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Api.Migrations
{
    // Обмежує довжину тексту коментаря на рівні бази даних.
    /// <inheritdoc />
    public partial class LimitTicketCommentText : Migration
    {
        // Обмежує довжину Unicode-тексту коментаря до 2000 символів на рівні БД.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Text",
                table: "TicketComments",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
        }

        // Повертає попередній тип nvarchar(max).
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Text",
                table: "TicketComments",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);
        }
    }
}
