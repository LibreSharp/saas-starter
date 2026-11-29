using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApiHost.Data.EfCore.Migrations;

/// <inheritdoc />
public partial class _20261129080313_AddCookieConsent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ConsentAnalytics",
            table: "AspNetUsers",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ConsentGivenAt",
            table: "AspNetUsers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "ConsentMarketing",
            table: "AspNetUsers",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "ConsentVersion",
            table: "AspNetUsers",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ConsentAnalytics",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "ConsentGivenAt",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "ConsentMarketing",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "ConsentVersion",
            table: "AspNetUsers");
    }
}
