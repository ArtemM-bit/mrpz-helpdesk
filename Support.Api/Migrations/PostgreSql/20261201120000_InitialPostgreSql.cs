using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Support.Api.Migrations.PostgreSql;

public partial class InitialPostgreSql : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", unicode: true, maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", category => category.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                FullName = table.Column<string>(type: "character varying(200)", unicode: true, maxLength: 200, nullable: false),
                IsSupportEmployee = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", user => user.Id);
            });

        migrationBuilder.CreateTable(
            name: "Tickets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", unicode: true, maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", unicode: true, maxLength: 4000, nullable: false),
                CategoryId = table.Column<int>(type: "integer", nullable: false),
                Priority = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AssigneeId = table.Column<int>(type: "integer", nullable: true),
                ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tickets", ticket => ticket.Id);
                table.ForeignKey(
                    name: "FK_Tickets_Categories_CategoryId",
                    column: ticket => ticket.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tickets_Users_AssigneeId",
                    column: ticket => ticket.AssigneeId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "TicketComments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorId = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(2000)", unicode: true, maxLength: 2000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TicketComments", comment => comment.Id);
                table.ForeignKey(
                    name: "FK_TicketComments_Tickets_TicketId",
                    column: comment => comment.TicketId,
                    principalTable: "Tickets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TicketComments_Users_AuthorId",
                    column: comment => comment.AuthorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "Categories",
            columns: new[] { "Id", "Name" },
            values: new object[,]
            {
                { 1, "обладнання" },
                { 2, "програмне забезпечення" },
                { 3, "мережа" },
                { 4, "доступ до облікового запису" },
                { 5, "інше" }
            });

        migrationBuilder.InsertData(
            table: "Users",
            columns: new[] { "Id", "FullName", "IsSupportEmployee" },
            values: new object[,]
            {
                { 1, "Олена Коваленко", false },
                { 2, "Іван Петренко", true }
            });

        migrationBuilder.CreateIndex(name: "IX_Tickets_AssigneeId", table: "Tickets", column: "AssigneeId");
        migrationBuilder.CreateIndex(name: "IX_Tickets_CategoryId", table: "Tickets", column: "CategoryId");
        migrationBuilder.CreateIndex(name: "IX_TicketComments_AuthorId", table: "TicketComments", column: "AuthorId");
        migrationBuilder.CreateIndex(name: "IX_TicketComments_TicketId", table: "TicketComments", column: "TicketId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "TicketComments");
        migrationBuilder.DropTable(name: "Tickets");
        migrationBuilder.DropTable(name: "Users");
        migrationBuilder.DropTable(name: "Categories");
    }
}
