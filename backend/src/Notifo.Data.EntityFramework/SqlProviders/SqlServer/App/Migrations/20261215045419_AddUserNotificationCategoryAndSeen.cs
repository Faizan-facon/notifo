using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Notifo.SqlProviders.SqlServer.App.Migrations
{
    /// <inheritdoc />
    public partial class AddUserNotificationCategoryAndSeen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "UserNotifications",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSeen",
                table: "UserNotifications",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Backfill the new columns from the JSON document, best effort: only spaces are trimmed.
            migrationBuilder.Sql("""
                UPDATE [UserNotifications]
                SET [IsSeen] = CASE WHEN JSON_QUERY(json.[Doc], '$.firstSeen') IS NOT NULL THEN 1 ELSE 0 END,
                    [Category] = NULLIF(LOWER(LEFT(COALESCE(
                        NULLIF(LTRIM(RTRIM(CASE WHEN ISJSON(document.[Data]) = 1 THEN JSON_VALUE(document.[Data], '$.category') END)), N''),
                        LTRIM(RTRIM(JSON_VALUE(json.[Doc], '$.properties.category')))), 400)), N'')
                FROM [UserNotifications]
                CROSS APPLY (SELECT CASE WHEN ISJSON([UserNotifications].[Doc]) = 1 THEN [UserNotifications].[Doc] ELSE N'{}' END AS [Doc]) AS json
                CROSS APPLY OPENJSON(json.[Doc]) WITH ([Data] nvarchar(max) '$.data') AS document;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_UserNotifications_AppId_UserId_IsDeleted_Category_IsSeen",
                table: "UserNotifications",
                columns: new[] { "AppId", "UserId", "IsDeleted", "Category", "IsSeen" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserNotifications_AppId_UserId_IsDeleted_Category_IsSeen",
                table: "UserNotifications");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "UserNotifications");

            migrationBuilder.DropColumn(
                name: "IsSeen",
                table: "UserNotifications");
        }
    }
}
