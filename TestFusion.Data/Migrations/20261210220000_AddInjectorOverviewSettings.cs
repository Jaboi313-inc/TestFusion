using Microsoft.EntityFrameworkCore.Migrations;

namespace TestFusion.Data.Migrations;

public partial class AddInjectorOverviewSettings : Migration {
    protected override void Up(MigrationBuilder migrationBuilder) {
        migrationBuilder.AddColumn<string>(name: "InjectorOverviewSettingsJson", table: "application_settings", type: "jsonb", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) {
        migrationBuilder.DropColumn(name: "InjectorOverviewSettingsJson", table: "application_settings");
    }
}
