using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Notifo.SqlProviders.Postgres.App.Migrations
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
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSeen",
                table: "UserNotifications",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Backfill the new columns from the JSON document with the same rules as NotificationCategory.
            // The documents are stored as text, so a row with unreadable JSON is skipped instead of failing the migration.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION pg_temp.notifo_json(value text) RETURNS jsonb AS $$
                BEGIN
                    RETURN value::jsonb;
                EXCEPTION WHEN others THEN
                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;

                CREATE OR REPLACE FUNCTION pg_temp.notifo_category(value jsonb) RETURNS text AS $$
                    SELECT CASE WHEN jsonb_typeof(value) = 'string'
                        THEN NULLIF(btrim(left(btrim(regexp_replace(lower(value #>> '{}'), '[[:cntrl:]]', '', 'g')), 400)), '')
                    END
                $$ LANGUAGE sql;

                UPDATE "UserNotifications" AS target
                SET "IsSeen" = COALESCE(jsonb_typeof(source.doc -> 'firstSeen') = 'object', FALSE),
                    "Category" = COALESCE(
                        pg_temp.notifo_category(pg_temp.notifo_json(source.doc ->> 'data') -> 'category'),
                        pg_temp.notifo_category(source.doc -> 'properties' -> 'category'))
                FROM (SELECT "DocId", pg_temp.notifo_json("Doc") AS doc FROM "UserNotifications") AS source
                WHERE target."DocId" = source."DocId";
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
