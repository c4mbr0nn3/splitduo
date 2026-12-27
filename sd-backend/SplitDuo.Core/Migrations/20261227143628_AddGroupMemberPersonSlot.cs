using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SplitDuo.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupMemberPersonSlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "person_slot",
                table: "group_members",
                type: "integer",
                nullable: true);

            // Until now the frontend numbered people by sorting the public GUIDs of a group's current
            // members, so the same order gives everyone the slot, and the color, they already have.
            // Raw SQL bypasses the soft-delete query filter, hence the explicit deleted_at. Deleted
            // accounts are numbered too, because balances still list them. DENSE_RANK keeps one number
            // for a user who has two current memberships in a group, which no constraint prevents.
            migrationBuilder.Sql(
                """
                UPDATE group_members
                SET person_slot = numbered.slot
                FROM (
                    SELECT gm.id, DENSE_RANK() OVER (PARTITION BY gm.group_id ORDER BY u.guid) AS slot
                    FROM group_members gm
                    JOIN users u ON u.id = gm.user_id
                    WHERE gm.deleted_at IS NULL
                ) AS numbered
                WHERE group_members.id = numbered.id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "person_slot",
                table: "group_members");
        }
    }
}
