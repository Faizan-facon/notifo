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
                SET LOCAL statement_timeout = '15min';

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
                SET "IsSeen" = source.is_seen,
                    "Category" = source.category
                FROM (
                    SELECT
                        "DocId",
                        COALESCE(jsonb_typeof(parsed.doc -> 'firstSeen') = 'object', FALSE) AS is_seen,
                        COALESCE(
                            pg_temp.notifo_category(pg_temp.notifo_json(parsed.doc ->> 'data') -> 'category'),
                            pg_temp.notifo_category(parsed.doc -> 'properties' -> 'category')) AS category
                    FROM (
                        SELECT "DocId", pg_temp.notifo_json("Doc") AS doc
                        FROM "UserNotifications"
                    ) AS parsed
                ) AS source
                WHERE target."DocId" = source."DocId"
                  AND (target."IsSeen" IS DISTINCT FROM source.is_seen OR target."Category" IS DISTINCT FROM source.category);

                DROP FUNCTION IF EXISTS pg_temp.notifo_category(jsonb);
                DROP FUNCTION IF EXISTS pg_temp.notifo_json(text);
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
