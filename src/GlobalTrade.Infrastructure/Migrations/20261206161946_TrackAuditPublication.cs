using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GlobalTrade.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TrackAuditPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AuditPublishedAt",
                table: "OutboxMessages",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_AuditPublishedAt_CreatedAt",
                table: "OutboxMessages",
                columns: new[] { "AuditPublishedAt", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_AuditPublishedAt_CreatedAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "AuditPublishedAt",
                table: "OutboxMessages");
        }
    }
}
