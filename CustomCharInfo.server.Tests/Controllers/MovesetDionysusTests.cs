using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class MovesetDionysusTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int ModderId = 5;
        private const int HookId = 1;
        private const int ArticleId = 1;

        public MovesetDionysusTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.Series.Add(new Series { SeriesId = 1, SeriesName = "Test Series" });
            _db.Context.HookableStatuses.Add(new HookableStatus { HookableStatusId = HookableStatuses.Untested, Name = "Untested" });
            _db.Context.Hooks.Add(new Hook { HookId = HookId, Offset = "af9350", Description = "On attack", HookableStatusId = HookableStatuses.Untested });
            _db.Context.Articles.Add(new Article { ArticleId = ArticleId, VanillaCharInternalName = "mario", ArticleName = "fireball" });
            _db.Context.SaveChanges();
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder, ModderId);
            SeedData.AddModder(_db.Context, ModderId, "modder-1", "Modder");
        }

        public void Dispose() => _db.Dispose();

        private MovesetController CreateController()
        {
            var userManager = MockUserManagerFactory.Create("modder-1", _db.Context.Users);
            var controller = new MovesetController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private static CreateMovesetDto Dto(int? mode, int? count = null, int edition = Editions.Both, bool slotHook = false) => new()
        {
            ModdedCharName = "Waluigi",
            VanillaCharInternalName = "mario",
            SeriesId = 1,
            SlottedId = "waluigi",
            ReplacementId = "waluigi",
            SlotsStart = 8,
            SlotsEnd = 15,
            IsSlottable = false,
            ReleaseStateId = ReleaseStates.Released,
            PrivateMoveset = false,
            DionysusMode = mode,
            DionysusSlotCount = count,
            DependencyIds = new List<int>(),
            Hooks = new List<MovesetHookDto> { new() { HookId = HookId, Edition = edition, SlotHookUnderDionysus = slotHook } },
            Articles = new List<MovesetArticleDto> { new() { ArticleId = ArticleId, ModdedName = "wah", Edition = edition } },
            Modders = new List<MovesetModderDto> { new() { ModderId = ModderId, RoleIds = new List<int> { ContributionRoles.Coding } } }
        };

        private async Task<Moveset> CreateAsync(CreateMovesetDto dto)
        {
            var created = Assert.IsType<CreatedAtActionResult>((await CreateController().PostMoveset(dto)).Result);
            var id = Assert.IsType<Moveset>(created.Value).MovesetId;
            return Stored(id);
        }

        private Moveset Stored(int id) => _db.Context.Movesets
            .AsNoTracking()
            .Include(m => m.MovesetHooks)
            .Include(m => m.MovesetArticles)
            .Single(m => m.MovesetId == id);

        [Fact]
        public async Task Create_WithoutAMode_IsNonDionysusOnly_AndDropsDionysusFields()
        {
            var moveset = await CreateAsync(Dto(null, count: 12, edition: Editions.DionysusOnly, slotHook: true));

            Assert.Equal(DionysusModes.NonDionysusOnly, moveset.DionysusMode);
            Assert.Null(moveset.DionysusSlotCount);
            Assert.Equal(8, moveset.SlotsStart);
            Assert.Equal(Editions.Both, moveset.MovesetHooks.Single().Edition);
            Assert.False(moveset.MovesetHooks.Single().SlotHookUnderDionysus);
            Assert.Equal(Editions.Both, moveset.MovesetArticles.Single().Edition);
        }

        [Fact]
        public async Task Create_DionysusOnly_ClearsSlots_DefaultsTheCount_AndKeepsTheSlotHook()
        {
            var moveset = await CreateAsync(Dto(DionysusModes.DionysusOnly, edition: Editions.NonDionysusOnly, slotHook: true));

            Assert.Equal(DionysusModes.DionysusOnly, moveset.DionysusMode);
            Assert.Equal(8, moveset.DionysusSlotCount);
            Assert.Null(moveset.SlotsStart);
            Assert.Null(moveset.SlotsEnd);
            Assert.True(moveset.IsSlottable);
            Assert.Equal(Editions.Both, moveset.MovesetHooks.Single().Edition);
            Assert.True(moveset.MovesetHooks.Single().SlotHookUnderDionysus);
        }

        [Fact]
        public async Task Create_Both_KeepsSlotsCountAndRowEditions()
        {
            var moveset = await CreateAsync(Dto(DionysusModes.Both, count: 16, edition: Editions.DionysusOnly, slotHook: true));

            Assert.Equal(DionysusModes.Both, moveset.DionysusMode);
            Assert.Equal(16, moveset.DionysusSlotCount);
            Assert.Equal(8, moveset.SlotsStart);
            Assert.False(moveset.IsSlottable);
            Assert.Equal(Editions.DionysusOnly, moveset.MovesetHooks.Single().Edition);
            Assert.True(moveset.MovesetHooks.Single().SlotHookUnderDionysus);
            Assert.Equal(Editions.DionysusOnly, moveset.MovesetArticles.Single().Edition);
        }

        [Fact]
        public async Task Create_Both_ANonDionysusOnlyHook_CannotBeASlotHook()
        {
            var moveset = await CreateAsync(Dto(DionysusModes.Both, edition: Editions.NonDionysusOnly, slotHook: true));

            Assert.Equal(Editions.NonDionysusOnly, moveset.MovesetHooks.Single().Edition);
            Assert.False(moveset.MovesetHooks.Single().SlotHookUnderDionysus);
        }

        [Theory]
        [InlineData(4, null, Editions.Both)]
        [InlineData(DionysusModes.Both, 0, Editions.Both)]
        [InlineData(DionysusModes.Both, 257, Editions.Both)]
        [InlineData(DionysusModes.Both, 8, 3)]
        public async Task Create_RefusesBadDionysusValues(int mode, int? count, int edition)
        {
            var result = await CreateController().PostMoveset(Dto(mode, count, edition));

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }

        [Fact]
        public async Task Update_ChangesTheMode_AndLogsItInTheDiff()
        {
            var id = (await CreateAsync(Dto(DionysusModes.NonDionysusOnly))).MovesetId;

            var result = await CreateController().PutMoveset(id, Dto(DionysusModes.Both, count: 8, edition: Editions.DionysusOnly, slotHook: true));

            Assert.IsType<NoContentResult>(result);
            var moveset = Stored(id);
            Assert.Equal(DionysusModes.Both, moveset.DionysusMode);
            Assert.Equal(8, moveset.DionysusSlotCount);
            Assert.True(moveset.MovesetHooks.Single().SlotHookUnderDionysus);

            var diff = _db.Context.ActionLogs.AsNoTracking()
                .Where(a => a.ItemId == id && a.Diff != null)
                .Select(a => a.Diff!)
                .Single();
            Assert.Contains("Dionysus", diff);
            Assert.Contains("slot hook under Dionysus", diff);
        }

        [Fact]
        public async Task Detail_CarriesTheModeCountAndRowEditions()
        {
            var id = (await CreateAsync(Dto(DionysusModes.Both, count: 12, edition: Editions.DionysusOnly, slotHook: true))).MovesetId;

            var detail = await _db.Context.Movesets
                .Where(m => m.MovesetId == id)
                .Select(CustomCharInfo.server.Helpers.MovesetDetailProjection.FromMoveset)
                .SingleAsync();

            Assert.Equal(DionysusModes.Both, detail.DionysusMode);
            Assert.Equal(12, detail.DionysusSlotCount);
            Assert.Equal(Editions.DionysusOnly, detail.MovesetArticles.Single().Edition);
            Assert.Equal(Editions.DionysusOnly, detail.MovesetHooks.Single().Edition);
            Assert.True(detail.MovesetHooks.Single().SlotHookUnderDionysus);
        }
    }
}
