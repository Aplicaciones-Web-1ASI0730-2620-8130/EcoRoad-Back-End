using EcoRoad.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EcoRoad.Shared.Infrastructure.Persistence.EntityFrameworkCore.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261127120000_AddFieldEvidenceAttachments")]
public partial class AddFieldEvidenceAttachments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "file_name", table: "field_evidences",
            type: "varchar(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<string>(name: "content_type", table: "field_evidences",
            type: "varchar(40)", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<byte[]>(name: "file_data", table: "field_evidences",
            type: "mediumblob", nullable: true);
        migrationBuilder.AddColumn<string>(name: "sha256", table: "field_evidences",
            type: "char(64)", maxLength: 64, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "file_name", table: "field_evidences");
        migrationBuilder.DropColumn(name: "content_type", table: "field_evidences");
        migrationBuilder.DropColumn(name: "file_data", table: "field_evidences");
        migrationBuilder.DropColumn(name: "sha256", table: "field_evidences");
    }
}
