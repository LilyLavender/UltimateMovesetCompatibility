using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class MovesetDuplicateRowTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int ModderId = 5;

        public MovesetDuplicateRowTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.Series.Add(new Series { SeriesId = 1, SeriesName = "Test Series" });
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

        private static CreateMovesetDto Dto() => new()
        {
            ModdedCharName = "Waluigi",
            VanillaCharInternalName = "mario",
            SeriesId = 1,
            SlottedId = "waluigi",
            ReplacementId = "waluigi",
            ReleaseStateId = ReleaseStates.Released,
            PrivateMoveset = false,
            DependencyIds = new List<int>(),
            Hooks = new List<MovesetHookDto>(),
            Articles = new List<MovesetArticleDto>(),
            Modders = new List<MovesetModderDto> { new() { ModderId = ModderId, RoleIds = new List<int> { ContributionRoles.Coding } } }
        };

        private static CreateMovesetDto WithRepeatedHook()
        {
            var dto = Dto();
            dto.Hooks = new List<MovesetHookDto> { new() { HookId = 1 }, new() { HookId = 1, Description = "Again" } };
            return dto;
        }

        private static CreateMovesetDto WithRepeatedArticle()
        {
            var dto = Dto();
            dto.Articles = new List<MovesetArticleDto>
            {
                new() { ArticleId = 1, ModdedName = "one" },
                new() { ArticleId = 1, ModdedName = "two" }
            };
            return dto;
        }

        [Fact]
        public async Task Create_SameHookTwice_ReturnsBadRequest()
        {
            var result = await CreateController().PostMoveset(WithRepeatedHook());

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Empty(_db.Context.Movesets);
        }

        [Fact]
        public async Task Create_SameArticleTwice_ReturnsBadRequest()
        {
            var result = await CreateController().PostMoveset(WithRepeatedArticle());

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Empty(_db.Context.Movesets);
        }

        [Fact]
        public async Task Update_SameHookTwice_ReturnsBadRequest()
        {
            var created = Assert.IsType<CreatedAtActionResult>((await CreateController().PostMoveset(Dto())).Result);
            var id = Assert.IsType<Moveset>(created.Value).MovesetId;

            var result = await CreateController().PutMoveset(id, WithRepeatedHook());

            Assert.IsType<BadRequestObjectResult>(result);
        }
    }
}
