using Microsoft.EntityFrameworkCore.Migrations;

namespace TestFusion.Data.Migrations;

public partial class AddSynchronizationReportLimit : Migration {
    protected override void Up(MigrationBuilder migrationBuilder) {
        migrationBuilder.AddColumn<int>(name: "ManualMaxReportsPerSync", table: "application_settings", type: "integer", nullable: false, defaultValue: 5);
        migrationBuilder.AddColumn<int>(name: "AutomaticMaxReportsPerSync", table: "application_settings", type: "integer", nullable: false, defaultValue: 5);
    }

    protected override void Down(MigrationBuilder migrationBuilder) {
        migrationBuilder.DropColumn(name: "ManualMaxReportsPerSync", table: "application_settings");
        migrationBuilder.DropColumn(name: "AutomaticMaxReportsPerSync", table: "application_settings");
    }
}
