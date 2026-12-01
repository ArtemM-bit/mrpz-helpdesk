using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Support.Api.Migrations
{
    // Додає до заявки необов’язковий термін виконання.
    /// <inheritdoc />
    public partial class AddTicketDueAt : Migration
    {
        // Додає необов’язковий термін виконання. Наявні заявки отримують NULL.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DueAt",
                table: "Tickets",
                type: "datetimeoffset",
                nullable: true);
        }

        // Видаляє колонку терміну виконання разом зі збереженими значеннями.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "Tickets");
        }
    }
}
