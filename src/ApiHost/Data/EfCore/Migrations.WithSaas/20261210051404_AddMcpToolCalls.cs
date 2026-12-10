using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApiHost.Data.EfCore.Migrations;

/// <inheritdoc />
public partial class _20261210051404_AddMcpToolCalls : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "McpToolCalls",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                Via = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                CredentialId = table.Column<Guid>(type: "uuid", nullable: false),
                CredentialName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Tool = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Arguments = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                Succeeded = table.Column<bool>(type: "boolean", nullable: false),
                Error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                DurationMs = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_McpToolCalls", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_McpToolCalls_OrganisationId_At",
            table: "McpToolCalls",
            columns: new[] { "OrganisationId", "At" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "McpToolCalls");
    }
}
