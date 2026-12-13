using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class MediaControllerTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        public MediaControllerTests()
        {
            SeedData.SeedLookups(_db.Context);
            SeedData.AddUser(_db.Context, "admin-1", UserTypes.Admin);
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder);
        }

        public void Dispose() => _db.Dispose();

        private MediaController CreateController(string? currentUserId = null)
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new MediaController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private void AddMoveset(int id, string slottedId, bool isPrivate = false, int? state = null)
        {
            _db.Context.Movesets.Add(new Moveset
            {
                MovesetId = id,
                ModdedCharName = $"Char{id}",
                VanillaCharInternalName = "mario",
                SlottedId = slottedId,
                PrivateMoveset = isPrivate,
                ReleaseStateId = ReleaseStates.Released,
                MovesetMedia = new List<MovesetMedia>
                {
                    new() { MovesetMediaId = id * 10 + 1, Kind = MediaKinds.Image, Url = $"https://img.example/{id}-1.png", SortOrder = 0 },
                    new() { MovesetMediaId = id * 10 + 2, Kind = MediaKinds.Video, Url = $"https://www.youtube.com/watch?v=aaaaaaaaaa{id}", SortOrder = 1 },
                }
            });
            _db.Context.SaveChanges();
            if (state != null)
                SeedData.AddActionLog(_db.Context, id, acceptanceStateId: state.Value, DateTime.UtcNow, userId: "admin-1");
        }

        private static List<int> Ids(ActionResult<List<MediaPickDto>> result) =>
            Assert.IsType<List<MediaPickDto>>(Assert.IsType<OkObjectResult>(result.Result).Value)
                .Select(m => m.MovesetMediaId).ToList();

        [Fact]
        public async Task GetAllMedia_IsAdminOnly()
        {
            Assert.IsType<ForbidResult>((await CreateController("modder-1").GetAllMedia()).Result);
        }

        [Fact]
        public async Task GetAllMedia_LeavesOutPrivateAndBlockedMovesets()
        {
            AddMoveset(1, "one", state: AcceptanceStates.Accepted);
            AddMoveset(2, "two", isPrivate: true);
            AddMoveset(3, "three", state: AcceptanceStates.PendingAdminHard);

            Assert.Equal(new[] { 11, 12 }, Ids(await CreateController("admin-1").GetAllMedia()));
        }

        [Fact]
        public async Task SetPicks_ReplacesTheWholeSet()
        {
            AddMoveset(1, "one");
            AddMoveset(2, "two");
            var controller = CreateController("admin-1");

            Assert.IsType<OkObjectResult>(await controller.SetPicks(new SetMediaPicksDto { MediaIds = new() { 11, 21 } }));
            Assert.IsType<OkObjectResult>(await controller.SetPicks(new SetMediaPicksDto { MediaIds = new() { 21, 22 } }));

            var picked = _db.Context.MovesetMedia.AsNoTracking().Where(m => m.IsPick).Select(m => m.MovesetMediaId).OrderBy(x => x).ToList();
            Assert.Equal(new[] { 21, 22 }, picked);
        }

        [Fact]
        public async Task SetPicks_RefusesNonAdminsAndUnknownItems()
        {
            AddMoveset(1, "one");

            Assert.IsType<ForbidResult>(await CreateController("modder-1").SetPicks(new SetMediaPicksDto { MediaIds = new() { 11 } }));
            Assert.IsType<NotFoundObjectResult>(await CreateController("admin-1").SetPicks(new SetMediaPicksDto { MediaIds = new() { 11, 999 } }));
            Assert.False(_db.Context.MovesetMedia.AsNoTracking().Any(m => m.IsPick));
        }

        [Fact]
        public async Task GetPicks_IsOpenToAnyone_AndOnlyShowsPicksOfPublicMovesets()
        {
            AddMoveset(1, "one");
            AddMoveset(2, "two", isPrivate: true);
            await CreateController("admin-1").SetPicks(new SetMediaPicksDto { MediaIds = new() { 12, 21 } });

            var result = await CreateController().GetPicks();

            var pick = Assert.Single(Assert.IsType<List<MediaPickDto>>(Assert.IsType<OkObjectResult>(result.Result).Value));
            Assert.Equal(12, pick.MovesetMediaId);
            Assert.Equal("Char1", pick.ModdedCharName);
            Assert.Equal("one", pick.SlottedId);
        }

        [Fact]
        public async Task GetPicks_ListsOnlyTheModdersShownOnTheCard()
        {
            AddMoveset(1, "one");
            SeedData.AddModder(_db.Context, 5, "modder-1", "Shown");
            SeedData.AddModder(_db.Context, 6, "admin-1", "Hidden");
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = 1, ModderId = 5, ShowOnCard = true });
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = 1, ModderId = 6, ShowOnCard = false });
            _db.Context.SaveChanges();
            await CreateController("admin-1").SetPicks(new SetMediaPicksDto { MediaIds = new() { 11 } });

            var result = await CreateController().GetPicks();

            var pick = Assert.Single(Assert.IsType<List<MediaPickDto>>(Assert.IsType<OkObjectResult>(result.Result).Value));
            Assert.Equal(new[] { 5 }, pick.ModderIds);
        }
    }
}
