using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Services;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    // Hooks that carry a vtable identity, with or without an offset.
    public class HookVtableTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int FighterSlotId = 1;
        private const int WeaponSlotId = 2;
        private const int ArticleId = 1;

        public HookVtableTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.HookableStatuses.Add(new HookableStatus { HookableStatusId = HookableStatuses.Untested, Name = "Untested" });
            _db.Context.VtableSlots.AddRange(
                new VtableSlot { VtableSlotId = FighterSlotId, Target = VtableTargets.Fighter, SlotIndex = 13, Name = "OnFrame5" },
                new VtableSlot { VtableSlotId = WeaponSlotId, Target = VtableTargets.Weapon, SlotIndex = 35, Name = "OnSearch" },
                new VtableSlot { VtableSlotId = 3, Target = VtableTargets.Fighter, SlotIndex = 14, Name = "Unk14" });
            _db.Context.Articles.Add(new Article { ArticleId = ArticleId, VanillaCharInternalName = "mario", ArticleName = "fireball" });
            _db.Context.SaveChanges();
            SeedData.AddGameVersion(_db.Context, 1, "13.0.4", 1);
            SeedData.AddUser(_db.Context, "modder-1", userTypeId: UserTypes.Modder);
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
        }

        public void Dispose() => _db.Dispose();

        private HookController CreateController(string? currentUserId = "modder-1")
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new HookController(_db.Context, userManager.Object, new HookOffsetService(_db.Context));
            controller.SetFakeUser();
            return controller;
        }

        private static CreateHookDto Dto(string? offset, HookVtableInputDto? vtable) => new()
        {
            Offset = offset,
            Vtable = vtable,
            Description = "On frame",
            HookableStatusId = HookableStatuses.Untested
        };

        private static HookVtableInputDto Fighter(string? kind = "mario") => new() { VtableSlotId = FighterSlotId, VanillaCharInternalName = kind };

        private static HookVtableInputDto Weapon(int? articleId = ArticleId) => new() { VtableSlotId = WeaponSlotId, ArticleId = articleId };

        private Hook StoredHook() => _db.Context.Hooks.AsNoTracking().Single();

        [Fact]
        public async Task Create_WithNeitherOffsetNorSlot_IsRejected()
        {
            var result = await CreateController().CreateHook(Dto(null, null));

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Empty(_db.Context.Hooks);
        }

        [Fact]
        public async Task Create_WithOnlyAFighterSlot_StoresNoOffsetAndNoOffsetRows()
        {
            var result = await CreateController().CreateHook(Dto(null, Fighter()));

            Assert.IsType<CreatedAtActionResult>(result.Result);
            var hook = StoredHook();
            Assert.Null(hook.Offset);
            Assert.Equal(FighterSlotId, hook.VtableSlotId);
            Assert.Equal("mario", hook.VanillaCharInternalName);
            Assert.Null(hook.ArticleId);
            Assert.Empty(_db.Context.HookOffsets);
        }

        [Fact]
        public async Task Create_WithoutAnyGameVersion_StillAcceptsASlotOnlyHook()
        {
            _db.Context.GameVersions.RemoveRange(_db.Context.GameVersions);
            _db.Context.SaveChanges();

            var result = await CreateController().CreateHook(Dto(null, Fighter()));

            Assert.IsType<CreatedAtActionResult>(result.Result);
        }

        [Fact]
        public async Task Create_WithOffsetAndWeaponSlot_StoresBoth()
        {
            // The fighter kind is dropped, since a weapon slot is identified by its article.
            var vtable = Weapon();
            vtable.VanillaCharInternalName = "mario";

            var result = await CreateController().CreateHook(Dto("0x1234", vtable));

            Assert.IsType<CreatedAtActionResult>(result.Result);
            var hook = StoredHook();
            Assert.Equal("1234", hook.Offset);
            Assert.Equal(WeaponSlotId, hook.VtableSlotId);
            Assert.Equal(ArticleId, hook.ArticleId);
            Assert.Null(hook.VanillaCharInternalName);
            Assert.Single(_db.Context.HookOffsets);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("nobody")]
        public async Task Create_FighterSlotWithoutAKnownKind_IsRejected(string? kind)
        {
            var result = await CreateController().CreateHook(Dto(null, Fighter(kind)));

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(99)]
        public async Task Create_WeaponSlotWithoutAKnownArticle_IsRejected(int? articleId)
        {
            var result = await CreateController().CreateHook(Dto(null, Weapon(articleId)));

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }

        [Fact]
        public async Task Create_UnknownSlot_IsRejected()
        {
            var result = await CreateController().CreateHook(Dto(null, new HookVtableInputDto { VtableSlotId = 99, VanillaCharInternalName = "mario" }));

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }

        [Fact]
        public async Task Create_TwoHooksOnTheSameKindAndSlot_AreBothAccepted()
        {
            await CreateController().CreateHook(Dto(null, Fighter()));
            var second = await CreateController().CreateHook(Dto("0x1234", Fighter()));

            Assert.IsType<CreatedAtActionResult>(second.Result);
            Assert.Equal(2, _db.Context.Hooks.Count());
        }

        [Fact]
        public async Task Update_AddsAnIdentityToAnExistingHook_AndLogsIt()
        {
            SeedData.AddHookWithOffset(_db.Context, 7, "1234", gameVersionId: 1);

            var result = await CreateController().UpdateHook(7, new UpdateHookDto { Vtable = Fighter() });

            Assert.IsType<NoContentResult>(result);
            var hook = StoredHook();
            Assert.Equal("1234", hook.Offset);
            Assert.Equal(FighterSlotId, hook.VtableSlotId);
            Assert.Contains("mario OnFrame5", _db.Context.ActionLogs.Single().Diff);
        }

        [Fact]
        public async Task Update_WithoutVtable_LeavesTheIdentityAlone()
        {
            await CreateController().CreateHook(Dto(null, Fighter()));
            var id = StoredHook().HookId;

            await CreateController().UpdateHook(id, new UpdateHookDto { Description = "Renamed" });

            Assert.Equal(FighterSlotId, StoredHook().VtableSlotId);
        }

        [Fact]
        public async Task Update_ClearingTheIdentityOfAHookWithoutAnOffset_IsRejected()
        {
            await CreateController().CreateHook(Dto(null, Fighter()));
            var id = StoredHook().HookId;

            var result = await CreateController().UpdateHook(id, new UpdateHookDto { Vtable = new HookVtableInputDto() });

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(FighterSlotId, StoredHook().VtableSlotId);
        }

        [Fact]
        public async Task Update_ClearingAnIdentityAMovesetUsesThroughSmashline_IsRejected()
        {
            await CreateController().CreateHook(Dto("0x1234", Fighter()));
            var id = StoredHook().HookId;
            _db.Context.Movesets.Add(new Moveset { MovesetId = 1, ModdedCharName = "Char", VanillaCharInternalName = "mario", SlottedId = "char", ReleaseStateId = ReleaseStates.Released });
            _db.Context.MovesetHooks.Add(new MovesetHook { MovesetId = 1, HookId = id, Method = HookMethods.SmashlineKind });
            _db.Context.SaveChanges();

            var result = await CreateController().UpdateHook(id, new UpdateHookDto { Vtable = new HookVtableInputDto() });

            Assert.IsType<ConflictObjectResult>(result);
        }

        [Fact]
        public async Task Update_ClearingAnUnusedIdentity_RemovesIt()
        {
            await CreateController().CreateHook(Dto("0x1234", Fighter()));
            var id = StoredHook().HookId;

            var result = await CreateController().UpdateHook(id, new UpdateHookDto { Vtable = new HookVtableInputDto() });

            Assert.IsType<NoContentResult>(result);
            var hook = StoredHook();
            Assert.Null(hook.VtableSlotId);
            Assert.Null(hook.VanillaCharInternalName);
        }

        [Fact]
        public async Task SetOffset_FirstOffsetOfASlotOnlyHook_IsCarriedToLaterVersions()
        {
            SeedData.AddGameVersion(_db.Context, 2, "13.0.5", 2);
            await CreateController().CreateHook(Dto(null, Fighter()));
            var id = StoredHook().HookId;

            var result = await CreateController().SetHookOffset(id, 1, new ConfirmHookOffsetDto { Offset = "0x1234" });

            Assert.IsType<OkObjectResult>(result.Result);
            Assert.Equal(2, _db.Context.HookOffsets.Count(o => o.HookId == id));
            Assert.Equal("1234", StoredHook().Offset);
        }

        [Fact]
        public async Task GetHooks_ReturnsTheIdentity_AndNoOffsetForASlotOnlyHook()
        {
            await CreateController().CreateHook(Dto(null, Weapon()));

            var ok = Assert.IsType<OkObjectResult>((await CreateController().GetHooks()).Result);
            var hook = Assert.Single(Assert.IsAssignableFrom<IEnumerable<HookDto>>(ok.Value));

            Assert.Null(hook.Offset);
            Assert.Empty(hook.Offsets);
            Assert.NotNull(hook.Vtable);
            Assert.Equal(VtableTargets.Weapon, hook.Vtable!.Target);
            Assert.Equal("OnSearch", hook.Vtable.SlotName);
            Assert.Equal("mario_fireball", hook.Vtable.Kind);
        }

        [Fact]
        public async Task GetHooks_AHookWithOnlyAnOffset_HasNoVtable()
        {
            SeedData.AddHookWithOffset(_db.Context, 7, "1234", gameVersionId: 1);
            _db.Context.ChangeTracker.Clear();

            var ok = Assert.IsType<OkObjectResult>((await CreateController().GetHooks()).Result);
            var hook = Assert.Single(Assert.IsAssignableFrom<IEnumerable<HookDto>>(ok.Value));

            Assert.Null(hook.Vtable);
        }

        [Fact]
        public async Task GetVtableSlots_ListsFighterSlotsFirst_InIndexOrder()
        {
            var ok = Assert.IsType<OkObjectResult>((await CreateController(null).GetVtableSlots()).Result);
            var slots = Assert.IsAssignableFrom<IEnumerable<VtableSlotDto>>(ok.Value).ToList();

            Assert.Equal(new[] { "OnFrame5", "Unk14", "OnSearch" }, slots.Select(s => s.Name));
        }

        [Fact]
        public async Task RenameVtableSlot_NonAdmin_IsForbidden()
        {
            var result = await CreateController().RenameVtableSlot(3, new RenameVtableSlotDto { Name = "OnThing" });

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task RenameVtableSlot_Admin_Renames()
        {
            var result = await CreateController("admin-1").RenameVtableSlot(3, new RenameVtableSlotDto { Name = " OnThing " });

            Assert.IsType<NoContentResult>(result);
            Assert.Equal("OnThing", _db.Context.VtableSlots.AsNoTracking().Single(s => s.VtableSlotId == 3).Name);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task RenameVtableSlot_EmptyName_IsRejected(string name)
        {
            var result = await CreateController("admin-1").RenameVtableSlot(3, new RenameVtableSlotDto { Name = name });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task RenameVtableSlot_ToANameTakenInTheSameTarget_IsRejected_ButAllowedAcrossTargets()
        {
            var taken = await CreateController("admin-1").RenameVtableSlot(3, new RenameVtableSlotDto { Name = "onframe5" });
            Assert.IsType<ConflictObjectResult>(taken);

            var acrossTargets = await CreateController("admin-1").RenameVtableSlot(3, new RenameVtableSlotDto { Name = "OnSearch" });
            Assert.IsType<NoContentResult>(acrossTargets);
        }
    }
}
