using Microsoft.EntityFrameworkCore.Migrations;

namespace TestFusion.Data.Migrations;

public partial class AddSynchronizationStatus : Migration {
    protected override void Up(MigrationBuilder migrationBuilder) {
        migrationBuilder.CreateTable(
            name: "synchronization_status",
            columns: table => new {
                Id = table.Column<int>(type: "integer", nullable: false),
                WorkerInstanceId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkerHeartbeatUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AutomaticSyncInProgress = table.Column<bool>(type: "boolean", nullable: false),
                NextAutomaticSyncUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastSuccessfulSyncUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_synchronization_status", x => x.Id));

        migrationBuilder.InsertData("synchronization_status", new[] { "Id", "AutomaticSyncInProgress" }, new object[] { 1, false });
    }

    protected override void Down(MigrationBuilder migrationBuilder) {
        migrationBuilder.DropTable("synchronization_status");
    }
}
