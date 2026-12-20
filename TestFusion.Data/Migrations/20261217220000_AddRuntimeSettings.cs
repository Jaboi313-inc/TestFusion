using Microsoft.EntityFrameworkCore.Migrations;

namespace TestFusion.Data.Migrations;

public partial class AddRuntimeSettings : Migration {
    protected override void Up(MigrationBuilder migrationBuilder) {
        migrationBuilder.AddColumn<bool>(name: "WorkerEnabled", table: "application_settings", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<int>(name: "DataFetchingIntervalMinutes", table: "application_settings", type: "integer", nullable: false, defaultValue: 720);
        migrationBuilder.AddColumn<int>(name: "WorkerHeartbeatSeconds", table: "application_settings", type: "integer", nullable: false, defaultValue: 1);
        migrationBuilder.AddColumn<int>(name: "LogRetentionDays", table: "application_settings", type: "integer", nullable: false, defaultValue: 30);
        migrationBuilder.AddColumn<int>(name: "SlowRequestMs", table: "application_settings", type: "integer", nullable: false, defaultValue: 2000);
        migrationBuilder.AddColumn<int>(name: "SlowAnalysisMs", table: "application_settings", type: "integer", nullable: false, defaultValue: 2000);
        migrationBuilder.AddColumn<int>(name: "SlowPdfGenerationMs", table: "application_settings", type: "integer", nullable: false, defaultValue: 3000);
        migrationBuilder.AddColumn<int>(name: "SlowCarbonXMs", table: "application_settings", type: "integer", nullable: false, defaultValue: 6000);
        migrationBuilder.AddColumn<int>(name: "SlowSynchronizationMs", table: "application_settings", type: "integer", nullable: false, defaultValue: 10000);
    }

    protected override void Down(MigrationBuilder migrationBuilder) {
        migrationBuilder.DropColumn(name: "WorkerEnabled", table: "application_settings");
        migrationBuilder.DropColumn(name: "DataFetchingIntervalMinutes", table: "application_settings");
        migrationBuilder.DropColumn(name: "WorkerHeartbeatSeconds", table: "application_settings");
        migrationBuilder.DropColumn(name: "LogRetentionDays", table: "application_settings");
        migrationBuilder.DropColumn(name: "SlowRequestMs", table: "application_settings");
        migrationBuilder.DropColumn(name: "SlowAnalysisMs", table: "application_settings");
        migrationBuilder.DropColumn(name: "SlowPdfGenerationMs", table: "application_settings");
        migrationBuilder.DropColumn(name: "SlowCarbonXMs", table: "application_settings");
        migrationBuilder.DropColumn(name: "SlowSynchronizationMs", table: "application_settings");
    }
}
