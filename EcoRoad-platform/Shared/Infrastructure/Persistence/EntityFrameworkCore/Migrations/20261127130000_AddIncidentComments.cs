using EcoRoad.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EcoRoad.Shared.Infrastructure.Persistence.EntityFrameworkCore.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261127130000_AddIncidentComments")]
public partial class AddIncidentComments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("comments_json", "environmental_incidents", "text",
            nullable: false, defaultValue: "[]");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("comments_json", "environmental_incidents");
}
