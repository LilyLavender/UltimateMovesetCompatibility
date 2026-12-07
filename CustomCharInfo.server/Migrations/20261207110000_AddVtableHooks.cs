using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261207110000_AddVtableHooks")]
    public partial class AddVtableHooks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VtableSlots",
                columns: table => new
                {
                    VtableSlotId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Target = table.Column<int>(type: "integer", nullable: false),
                    SlotIndex = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VtableSlots", x => x.VtableSlotId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VtableSlots_Target_SlotIndex",
                table: "VtableSlots",
                columns: new[] { "Target", "SlotIndex" },
                unique: true);

            // Hook reached by only vtable slot has no address
            migrationBuilder.AlterColumn<string>(
                name: "Offset",
                table: "Hooks",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10);

            migrationBuilder.AddColumn<int>(
                name: "VtableSlotId",
                table: "Hooks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VanillaCharInternalName",
                table: "Hooks",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ArticleId",
                table: "Hooks",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(name: "IX_Hooks_VtableSlotId", table: "Hooks", column: "VtableSlotId");
            migrationBuilder.CreateIndex(name: "IX_Hooks_VanillaCharInternalName", table: "Hooks", column: "VanillaCharInternalName");
            migrationBuilder.CreateIndex(name: "IX_Hooks_ArticleId", table: "Hooks", column: "ArticleId");

            migrationBuilder.AddForeignKey(
                name: "FK_Hooks_VtableSlots_VtableSlotId",
                table: "Hooks",
                column: "VtableSlotId",
                principalTable: "VtableSlots",
                principalColumn: "VtableSlotId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Hooks_VanillaChars_VanillaCharInternalName",
                table: "Hooks",
                column: "VanillaCharInternalName",
                principalTable: "VanillaChars",
                principalColumn: "VanillaCharInternalName",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Hooks_Articles_ArticleId",
                table: "Hooks",
                column: "ArticleId",
                principalTable: "Articles",
                principalColumn: "ArticleId",
                onDelete: ReferentialAction.Restrict);

            // Existing rows are all offset patches
            migrationBuilder.AddColumn<int>(
                name: "Method",
                table: "MovesetHooks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Accessed from Smashline 2's vtable_slots.rs 2026-12-07
            migrationBuilder.InsertData(
                table: "VtableSlots",
                columns: new[] { "Target", "SlotIndex", "Name" },
                columnTypes: new[] { "integer", "integer", "character varying(64)" },
                values: new object[,]
                {
                    { 1, 0, "Initialize" },
                    { 1, 1, "EventListenerInitialize" },
                    { 1, 2, "Unk2" },
                    { 1, 3, "SomeFuncSetter" },
                    { 1, 4, "Reset1" },
                    { 1, 5, "Reset2" },
                    { 1, 6, "Reset3" },
                    { 1, 7, "OnDeath" },
                    { 1, 8, "OnRebirth2" },
                    { 1, 9, "OnFrame1" },
                    { 1, 10, "OnFrame2" },
                    { 1, 11, "OnFrame3" },
                    { 1, 12, "OnFrame4" },
                    { 1, 13, "OnFrame5" },
                    { 1, 14, "Unk14" },
                    { 1, 15, "Unk15" },
                    { 1, 16, "Unk16" },
                    { 1, 17, "OnPreDamage" },
                    { 1, 18, "OnFrame6" },
                    { 1, 19, "OnFrame7" },
                    { 1, 20, "OnFrame8" },
                    { 1, 21, "OnPause" },
                    { 1, 22, "OnPauseFrame" },
                    { 1, 23, "OnUnpause" },
                    { 1, 24, "OnMatchGo" },
                    { 1, 25, "OnDeathReset1" },
                    { 1, 26, "OnDeathReset2" },
                    { 1, 27, "OnFrame9" },
                    { 1, 28, "OnFrame10" },
                    { 1, 29, "OnFrame11" },
                    { 1, 30, "OnStatusChange" },
                    { 1, 31, "OnSituationChange" },
                    { 1, 32, "Unk32" },
                    { 1, 33, "Unk33" },
                    { 1, 34, "Unk34" },
                    { 1, 35, "Unk35" },
                    { 1, 36, "OnAttack" },
                    { 1, 37, "Unk37" },
                    { 1, 38, "Unk38" },
                    { 1, 39, "Unk39" },
                    { 1, 40, "Unk40" },
                    { 1, 41, "OnAttackEvent" },
                    { 1, 42, "Unk42" },
                    { 1, 43, "OnStatusChange2" },
                    { 1, 44, "Unk44" },
                    { 1, 45, "OnSituationChange2" },
                    { 1, 46, "OnLinkEvent" },
                    { 1, 47, "Unk47" },
                    { 1, 48, "OnSearch" },
                    { 1, 49, "SomeKirbyEvent" },
                    { 1, 50, "OnShieldCollision" },
                    { 1, 51, "OnShieldCollision2" },
                    { 1, 52, "Unk52" },
                    { 1, 53, "Unk53" },
                    { 1, 54, "Unk54" },
                    { 1, 55, "OnShield" },
                    { 1, 56, "Unk56" },
                    { 1, 57, "Unk57" },
                    { 1, 58, "OnNotifyEventMscCmd" },
                    { 1, 59, "OnChangeMotion" },
                    { 1, 60, "Unk60" },
                    { 1, 61, "Unk61" },
                    { 1, 62, "Unk62" },
                    { 1, 63, "Unk63" },
                    { 1, 64, "Unk64" },
                    { 1, 65, "Unk65" },
                    { 1, 66, "OnGrabbed" },
                    { 1, 67, "Unk67" },
                    { 1, 68, "OnDamage" },
                    { 1, 69, "Unk69" },
                    { 1, 70, "Unk70" },
                    { 1, 71, "Unk71" },
                    { 1, 72, "Unk72" },
                    { 1, 73, "Unk73" },
                    { 1, 74, "Unk74" },
                    { 1, 75, "Unk75" },
                    { 1, 76, "Unk76" },
                    { 1, 77, "Unk77" },
                    { 1, 78, "Unk78" },
                    { 1, 79, "Unk79" },
                    { 1, 80, "Unk80" },
                    { 1, 81, "Unk81" },
                    { 1, 82, "Unk82" },
                    { 1, 83, "Unk83" },
                    { 1, 84, "Unk84" },
                    { 1, 85, "InitializeModules" },
                    { 1, 86, "Unk86" },
                    { 1, 87, "Unk87" },
                    { 1, 88, "Unk88" },
                    { 1, 89, "Unk89" },
                    { 1, 90, "Unk90" },
                    { 1, 91, "Unk91" },
                    { 1, 92, "Unk92" },
                    { 1, 93, "Unk93" },
                    { 1, 94, "Unk94" },
                    { 1, 95, "OnRebirth" },
                    { 1, 96, "Unk96" },
                    { 1, 97, "Unk97" },
                    { 1, 98, "Unk98" },
                    { 1, 99, "Unk99" },
                    { 1, 100, "Unk100" },
                    { 1, 101, "CheckCanTransitionStatus" },
                    { 1, 102, "Unk102" },
                    { 1, 103, "Unk103" },
                    { 1, 104, "Unk104" },
                    { 1, 105, "Unk105" },
                    { 1, 106, "Unk106" },
                    { 1, 107, "Unk107" },
                    { 1, 108, "Unk108" },
                    { 1, 109, "Unk109" },
                    { 1, 110, "Unk110" },
                    { 1, 111, "Unk111" },
                    { 1, 112, "Unk112" },
                    { 1, 113, "Unk113" },
                    { 1, 114, "Unk114" },
                    { 1, 115, "Unk115" },
                    { 1, 116, "Unk116" },
                    { 1, 117, "Unk117" },
                    { 1, 118, "Unk118" },
                    { 1, 119, "Unk119" },
                    { 1, 120, "Unk120" },
                    { 1, 121, "Unk121" },
                    { 1, 122, "Unk122" },
                    { 1, 123, "Unk123" },
                    { 1, 124, "Unk124" },
                    { 1, 125, "Unk125" },
                    { 1, 126, "Unk126" },
                    { 1, 127, "Unk127" },
                    { 1, 128, "Unk128" },
                    { 1, 129, "Unk129" },
                    { 1, 130, "Unk130" },
                    { 1, 131, "Unk131" },
                    { 1, 132, "Unk132" },
                    { 1, 133, "Unk133" },
                    { 1, 134, "Unk134" },
                    { 1, 135, "Unk135" },
                    { 1, 136, "Unk136" },
                    { 1, 137, "Unk137" },
                    { 1, 138, "OnGrab" },
                    { 1, 139, "Unk139" },
                    { 1, 140, "SoraEvent1" },
                    { 1, 141, "SoraEvent2" },
                    { 1, 142, "SoraEvent3" },
                    { 1, 143, "Unk143" },
                    { 1, 144, "Unk144" },
                    { 1, 145, "ItemHandGrip" },
                    { 2, 0, "Initialization" },
                    { 2, 1, "Unk1" },
                    { 2, 2, "Unk2" },
                    { 2, 3, "Unk3" },
                    { 2, 4, "Unk4" },
                    { 2, 5, "Unk5" },
                    { 2, 6, "WeaponGenerate1" },
                    { 2, 7, "WeaponGenerate2" },
                    { 2, 8, "WeaponGenerate3" },
                    { 2, 9, "OnWeaponRemove" },
                    { 2, 10, "Unk10" },
                    { 2, 11, "Unk11" },
                    { 2, 12, "WeaponNotifyEventMscCmd" },
                    { 2, 13, "WeaponLinkEvent" },
                    { 2, 14, "Unk14" },
                    { 2, 15, "Unk15" },
                    { 2, 16, "Unk16" },
                    { 2, 17, "Unk17" },
                    { 2, 18, "Unk18" },
                    { 2, 19, "Unk19" },
                    { 2, 20, "Unk20" },
                    { 2, 21, "Unk21" },
                    { 2, 22, "WeaponOnAttackLog" },
                    { 2, 23, "Unk23" },
                    { 2, 24, "Unk24" },
                    { 2, 25, "Unk25" },
                    { 2, 26, "Unk26" },
                    { 2, 27, "Unk27" },
                    { 2, 28, "Unk28" },
                    { 2, 29, "WeaponOnAttackMask" },
                    { 2, 30, "Unk30" },
                    { 2, 31, "OnWeaponReflect" },
                    { 2, 32, "Unk32" },
                    { 2, 33, "Unk33" },
                    { 2, 34, "Unk34" },
                    { 2, 35, "OnSearch" },
                    { 2, 36, "Unk36" },
                    { 2, 37, "Unk37" },
                    { 2, 38, "Unk38" },
                    { 2, 39, "Unk39" },
                    { 2, 40, "Unk40" },
                    { 2, 41, "Unk41" },
                    { 2, 42, "Unk42" },
                    { 2, 43, "OnShieldCollision1" },
                    { 2, 44, "OnShieldCollision2" },
                    { 2, 45, "OnReflectorCollision1" },
                    { 2, 46, "OnReflectorCollision2" },
                    { 2, 47, "Unk47" },
                    { 2, 48, "Unk48" },
                    { 2, 49, "Unk49" },
                    { 2, 50, "Unk50" },
                    { 2, 51, "Unk51" },
                    { 2, 52, "Unk52" },
                    { 2, 53, "Unk53" },
                    { 2, 54, "Unk54" },
                    { 2, 55, "Unk55" },
                    { 2, 56, "Unk56" },
                    { 2, 57, "Unk57" },
                    { 2, 58, "Unk58" },
                    { 2, 59, "Unk59" },
                    { 2, 60, "Unk60" },
                    { 2, 61, "Unk61" },
                    { 2, 62, "Unk62" },
                    { 2, 63, "Unk63" },
                    { 2, 64, "Unk64" },
                    { 2, 65, "Unk65" },
                    { 2, 66, "Unk66" },
                    { 2, 67, "Unk67" },
                    { 2, 68, "Unk68" },
                    { 2, 69, "Unk69" },
                    { 2, 70, "Unk70" },
                    { 2, 71, "Unk71" },
                    { 2, 72, "Unk72" },
                    { 2, 73, "Unk73" },
                    { 2, 74, "Unk74" },
                    { 2, 75, "Unk75" },
                    { 2, 76, "Unk76" },
                    { 2, 77, "Unk77" },
                    { 2, 78, "Unk78" },
                    { 2, 79, "Unk79" },
                    { 2, 80, "Unk80" },
                    { 2, 81, "Unk81" },
                    { 2, 82, "Unk82" },
                    { 2, 83, "Unk83" },
                    { 2, 84, "Unk84" },
                    { 2, 85, "Unk85" },
                    { 2, 86, "Unk86" },
                    { 2, 87, "Unk87" },
                    { 2, 88, "Unk88" },
                    { 2, 89, "Unk89" },
                    { 2, 90, "Unk90" },
                    { 2, 91, "Unk91" },
                    { 2, 92, "Unk92" },
                    { 2, 93, "Unk93" },
                    { 2, 94, "Unk94" },
                    { 2, 95, "Unk95" },
                    { 2, 96, "Unk96" },
                    { 2, 97, "Unk97" },
                    { 2, 98, "Unk98" },
                    { 2, 99, "Unk99" },
                    { 2, 100, "Unk100" },
                    { 2, 101, "Unk101" },
                    { 2, 102, "Unk102" },
                    { 2, 103, "Unk103" },
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Method", table: "MovesetHooks");

            migrationBuilder.DropForeignKey(name: "FK_Hooks_Articles_ArticleId", table: "Hooks");
            migrationBuilder.DropForeignKey(name: "FK_Hooks_VanillaChars_VanillaCharInternalName", table: "Hooks");
            migrationBuilder.DropForeignKey(name: "FK_Hooks_VtableSlots_VtableSlotId", table: "Hooks");

            migrationBuilder.DropIndex(name: "IX_Hooks_ArticleId", table: "Hooks");
            migrationBuilder.DropIndex(name: "IX_Hooks_VanillaCharInternalName", table: "Hooks");
            migrationBuilder.DropIndex(name: "IX_Hooks_VtableSlotId", table: "Hooks");

            migrationBuilder.DropColumn(name: "ArticleId", table: "Hooks");
            migrationBuilder.DropColumn(name: "VanillaCharInternalName", table: "Hooks");
            migrationBuilder.DropColumn(name: "VtableSlotId", table: "Hooks");

            migrationBuilder.Sql("DELETE FROM \"Hooks\" WHERE \"Offset\" IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Offset",
                table: "Hooks",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldNullable: true);

            migrationBuilder.DropTable(name: "VtableSlots");
        }
    }
}
