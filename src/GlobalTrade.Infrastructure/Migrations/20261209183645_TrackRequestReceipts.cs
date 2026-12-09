using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlobalTrade.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TrackRequestReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RequestReceipts",
                columns: table => new
                {
                    AccountId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    Operation = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    RequestKey = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    Fingerprint = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    ResponseJson = table.Column<string>(type: "longtext", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestReceipts", x => new { x.AccountId, x.Operation, x.RequestKey });
                })
                .Annotation("MySQL:Charset", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RequestReceipts");
        }
    }
}
