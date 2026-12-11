using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class MovesetConstantsTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int ModderId = 5;

        public MovesetConstantsTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.Series.Add(new Series { SeriesId = 1, SeriesName = "Test Series" });
            _db.Context.SaveChanges();
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder, ModderId);
            SeedData.AddModder(_db.Context, ModderId, "modder-1", "Modder");
        }

        public void Dispose() => _db.Dispose();

        private MovesetController CreateController(string? currentUserId = "modder-1")
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new MovesetController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private ConstantsController CreateConstantsController(string? currentUserId = null)
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new ConstantsController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private static CreateMovesetDto Dto(string slottedId = "waluigi", params MovesetConstantDto[] constants) => new()
        {
            ModdedCharName = "Waluigi",
            VanillaCharInternalName = "mario",
            SeriesId = 1,
            SlottedId = slottedId,
            ReplacementId = slottedId,
            ReleaseStateId = ReleaseStates.Released,
            PrivateMoveset = false,
            DependencyIds = new List<int>(),
            Hooks = new List<MovesetHookDto>(),
            Articles = new List<MovesetArticleDto>(),
            Modders = new List<MovesetModderDto> { new() { ModderId = ModderId, RoleIds = new List<int> { ContributionRoles.Coding } } },
            Constants = constants.ToList()
        };

        private static MovesetConstantDto Constant(string value, int kind = ConstantKinds.Flag, string? description = null) =>
            new() { Value = value, Kind = kind, Description = description };

        private async Task<int> CreateAsync(CreateMovesetDto dto)
        {
            var created = Assert.IsType<CreatedAtActionResult>((await CreateController().PostMoveset(dto)).Result);
            return Assert.IsType<Moveset>(created.Value).MovesetId;
        }

        private List<MovesetConstant> Stored(int movesetId) => _db.Context.MovesetConstants
            .AsNoTracking()
            .Where(c => c.MovesetId == movesetId)
            .OrderBy(c => c.SortOrder)
            .ToList();

        [Fact]
        public async Task Create_StoresConstantsNormalizedAndInOrder()
        {
            var id = await CreateAsync(Dto("waluigi", Constant("0x01ff", ConstantKinds.Int, " Timer "), Constant("a0")));

            var stored = Stored(id);
            Assert.Equal(new[] { "1FF", "A0" }, stored.Select(c => c.Value));
            Assert.Equal(ConstantKinds.Int, stored[0].Kind);
            Assert.Equal("Timer", stored[0].Description);
            Assert.Null(stored[1].Description);
        }

        [Theory]
        [InlineData("xyz", ConstantKinds.Flag)]
        [InlineData("123456789", ConstantKinds.Flag)]
        [InlineData("1F", 9)]
        public async Task Create_InvalidConstant_ReturnsBadRequest(string value, int kind)
        {
            var result = await CreateController().PostMoveset(Dto("waluigi", Constant(value, kind)));

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Empty(_db.Context.Movesets);
        }

        [Fact]
        public async Task Create_SameKindAndValueTwice_ReturnsBadRequest()
        {
            var result = await CreateController().PostMoveset(Dto("waluigi", Constant("1F", ConstantKinds.Status), Constant("0x1f", ConstantKinds.Status)));

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }

        [Fact]
        public async Task Create_SameValueUnderTwoKinds_StoresBoth()
        {
            var id = await CreateAsync(Dto("waluigi", Constant("400", ConstantKinds.Float), Constant("0x400", ConstantKinds.Status)));

            var stored = Stored(id);
            Assert.Equal(new[] { "400", "400" }, stored.Select(c => c.Value));
            Assert.Equal(new[] { ConstantKinds.Float, ConstantKinds.Status }, stored.Select(c => c.Kind));
        }

        [Fact]
        public async Task Update_ReplacesConstants_AndRecordsTheChange()
        {
            var id = await CreateAsync(Dto("waluigi", Constant("1F"), Constant("20")));

            // 1F stays with a new kind, 20 goes, 30 arrives.
            var result = await CreateController().PutMoveset(id, Dto("waluigi", Constant("30"), Constant("1F", ConstantKinds.Float)));

            Assert.IsType<NoContentResult>(result);
            var stored = Stored(id);
            Assert.Equal(new[] { "30", "1F" }, stored.Select(c => c.Value));
            Assert.Equal(ConstantKinds.Float, stored[1].Kind);
            var log = _db.Context.ActionLogs.OrderByDescending(l => l.ActionLogId).First();
            Assert.Contains("Constants", log.Diff);
            Assert.Contains("0x30 (Flag)", log.Diff);
        }

        [Fact]
        public async Task Update_WithoutConstants_KeepsThem()
        {
            var id = await CreateAsync(Dto("waluigi", Constant("1F")));
            var dto = Dto("waluigi");
            dto.Constants = null;

            var result = await CreateController().PutMoveset(id, dto);

            Assert.IsType<NoContentResult>(result);
            Assert.Equal("1F", Assert.Single(Stored(id)).Value);
        }

        [Fact]
        public async Task GetConstants_ListsInHexOrder_AndHidesPrivateMovesetsFromStrangers()
        {
            var visibleId = await CreateAsync(Dto("waluigi", Constant("100"), Constant("2F")));
            // A new moveset is hidden from strangers until an admin accepts it.
            SeedData.AddActionLog(_db.Context, visibleId, acceptanceStateId: AcceptanceStates.Accepted, DateTime.UtcNow.AddMinutes(1), userId: "modder-1");
            var secret = Dto("secret", Constant("5"));
            secret.PrivateMoveset = true;
            await CreateAsync(secret);

            var anonymous = Assert.IsType<OkObjectResult>((await CreateConstantsController().GetConstants()).Result);
            var owner = Assert.IsType<OkObjectResult>((await CreateConstantsController("modder-1").GetConstants()).Result);

            Assert.Equal(new[] { "2F", "100" }, Assert.IsType<List<ConstantUseDto>>(anonymous.Value).Select(c => c.Value));
            Assert.Equal(new[] { "5", "2F", "100" }, Assert.IsType<List<ConstantUseDto>>(owner.Value).Select(c => c.Value));
        }
    }
}
