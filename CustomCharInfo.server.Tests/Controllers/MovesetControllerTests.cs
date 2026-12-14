using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class MovesetControllerTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        public MovesetControllerTests()
        {
            SeedData.SeedLookups(_db.Context);
        }

        public void Dispose() => _db.Dispose();

        private MovesetController CreateController(string? currentUserId = null)
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new MovesetController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        // SlottedId can't contain digits, so a letters-only value is derived from the test moveset id
        // to keep it unique across AddMoveset calls in the same test.
        private static string SlottedIdFor(int id)
        {
            var n = id;
            var suffix = "";
            do
            {
                suffix = (char)('a' + (n % 26)) + suffix;
                n /= 26;
            } while (n > 0);
            return "slot" + suffix;
        }

        private static (List<Dictionary<string, object?>> movesets, object notFound) ReadBatch(IActionResult result)
        {
            var ok = Assert.IsType<OkObjectResult>(result);
            var movesets = ((System.Collections.IEnumerable)Prop<object>(ok.Value!, "Movesets")!)
                .Cast<Dictionary<string, object?>>().ToList();
            return (movesets, Prop<object>(ok.Value!, "NotFound")!);
        }

        [Fact]
        public async Task Batch_FindsByIdSlottedIdAndGamebananaId_AndListsTheMisses()
        {
            AddMoveset(1, "One");
            var two = AddMoveset(2, "Two");
            AddMoveset(3, "Three", modPageUrl: "https://gamebanana.com/mods/555");
            AddMoveset(4, "Four", modPageUrl: "https://gamebanana.com/mods/5556");

            var result = await CreateController().GetMovesetsBatch(new MovesetBatchDto
            {
                Ids = new() { 1, 99 },
                SlottedIds = new() { two.SlottedId.ToUpper(), "nope" },
                GamebananaIds = new() { 555, 777 }
            });

            var (movesets, notFound) = ReadBatch(result);
            Assert.Equal(new[] { 1, 2, 3 }, movesets.Select(m => (int)m["movesetId"]!).OrderBy(id => id));
            Assert.Equal(two.SlottedId, movesets.Single(m => (int)m["movesetId"]! == 2)["slottedId"]);
            Assert.NotNull(movesets[0]["hooks"]);
            Assert.NotNull(movesets[0]["dependencies"]);
            Assert.Equal(new[] { 99 }, Prop<List<int>>(notFound, "Ids"));
            Assert.Equal(new[] { "nope" }, Prop<List<string>>(notFound, "SlottedIds"));
            Assert.Equal(new[] { 777 }, Prop<List<int>>(notFound, "GamebananaIds"));
        }

        [Fact]
        public async Task Batch_PrivateMoveset_RedactedByIdAndNotFoundBySlottedId()
        {
            var secret = AddMoveset(1, "Secret", isPrivate: true);
            var controller = CreateController();

            var (byId, _) = ReadBatch(await controller.GetMovesetsBatch(new MovesetBatchDto { Ids = new() { 1 } }));
            var row = Assert.Single(byId);
            Assert.Equal("???", row["moddedCharName"]);
            Assert.Equal("???", row["slottedId"]);
            Assert.Null(row["hooks"]);
            Assert.Null(row["articles"]);

            var (bySlotted, notFound) = ReadBatch(await controller.GetMovesetsBatch(
                new MovesetBatchDto { SlottedIds = new() { secret.SlottedId } }));
            Assert.Empty(bySlotted);
            Assert.Equal(new[] { secret.SlottedId }, Prop<List<string>>(notFound, "SlottedIds"));
        }

        [Fact]
        public async Task Batch_NoKeysOrTooMany_ReturnsBadRequest()
        {
            var controller = CreateController();

            Assert.IsType<BadRequestObjectResult>(await controller.GetMovesetsBatch(new MovesetBatchDto()));
            Assert.IsType<BadRequestObjectResult>(await controller.GetMovesetsBatch(
                new MovesetBatchDto { Ids = Enumerable.Range(1, 101).ToList() }));
        }

        [Fact]
        public async Task RecordView_CountsByIdOrSlottedId_AndStampsTheTime()
        {
            var moveset = AddMoveset(1, "One");
            var controller = CreateController();

            Assert.IsType<NoContentResult>(await controller.RecordView("1"));
            Assert.IsType<NoContentResult>(await controller.RecordView(moveset.SlottedId.ToUpper()));
            Assert.IsType<NotFoundResult>(await controller.RecordView("nope"));

            var saved = _db.Context.Movesets.AsNoTracking().Single();
            Assert.Equal(2, saved.ViewCount);
            Assert.NotNull(saved.LastViewedAt);
        }

        [Fact]
        public async Task GetViewCounts_AdminOnly_MostViewedFirst()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            SeedData.AddUser(_db.Context, "modder-1", userTypeId: UserTypes.Modder);
            AddMoveset(1, "One");
            AddMoveset(2, "Two").ViewCount = 7;
            _db.Context.SaveChanges();

            Assert.IsType<ForbidResult>(await CreateController("modder-1").GetViewCounts());

            var ok = Assert.IsType<OkObjectResult>(await CreateController("admin-1").GetViewCounts());
            var first = ((System.Collections.IEnumerable)ok.Value!).Cast<object>().First();
            Assert.Equal("Two", Prop<string>(first, "Name"));
            Assert.Equal(7, Prop<int>(first, "ViewCount"));
        }

        [Fact]
        public async Task SetUpcomingOrder_NonAdmin_ReturnsForbid()
        {
            SeedData.AddUser(_db.Context, "modder-1", userTypeId: UserTypes.Modder);
            AddMoveset(1, "One");

            var result = await CreateController("modder-1").SetUpcomingOrder(new SetUpcomingOrderDto { MovesetIds = { 1 } });

            Assert.IsType<ForbidResult>(result);
            Assert.Null(_db.Context.Movesets.Single().UpcomingSortOrder);
        }

        [Fact]
        public async Task SetUpcomingOrder_NumbersListedMovesets_AndClearsTheRest()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            AddMoveset(1, "One");
            AddMoveset(2, "Two");
            AddMoveset(3, "Three").UpcomingSortOrder = 1;
            _db.Context.SaveChanges();
            var controller = CreateController("admin-1");

            var result = await controller.SetUpcomingOrder(new SetUpcomingOrderDto { MovesetIds = { 2, 1 } });

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(1, _db.Context.Movesets.Find(2)!.UpcomingSortOrder);
            Assert.Equal(2, _db.Context.Movesets.Find(1)!.UpcomingSortOrder);
            Assert.Null(_db.Context.Movesets.Find(3)!.UpcomingSortOrder);
        }

        [Fact]
        public async Task SetUpcomingOrder_UnknownOrDuplicateMoveset_ChangesNothing()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            AddMoveset(1, "One");
            var controller = CreateController("admin-1");

            Assert.IsType<NotFoundObjectResult>(await controller.SetUpcomingOrder(new SetUpcomingOrderDto { MovesetIds = { 1, 99 } }));
            Assert.IsType<BadRequestObjectResult>(await controller.SetUpcomingOrder(new SetUpcomingOrderDto { MovesetIds = { 1, 1 } }));
            Assert.Null(_db.Context.Movesets.Find(1)!.UpcomingSortOrder);
        }

        private Moveset AddMoveset(int id, string name, int releaseStateId = 1, bool isPrivate = false, bool? adminPick = null, DateOnly? releaseDate = null, string? modPageUrl = null)
        {
            var moveset = new Moveset
            {
                MovesetId = id,
                ModdedCharName = name,
                VanillaCharInternalName = "mario",
                SlottedId = SlottedIdFor(id),
                ReleaseStateId = releaseStateId,
                PrivateMoveset = isPrivate,
                AdminPick = adminPick,
                ReleaseDate = releaseDate,
                ModPageUrl = modPageUrl
            };
            _db.Context.Movesets.Add(moveset);
            _db.Context.SaveChanges();
            return moveset;
        }

        // The controller projects results into anonymous types, which are `internal` to the
        // server assembly - `dynamic` member access fails across the assembly boundary, so we
        // read properties via reflection instead.
        private static List<object> Unwrap(ActionResult<IEnumerable<object>> result)
        {
            var ok = Assert.IsType<OkObjectResult>(result.Result);
            return ((IEnumerable<object>)ok.Value!).ToList();
        }

        private static T? Prop<T>(object item, string name)
        {
            var value = item.GetType().GetProperty(name)!.GetValue(item);
            return (T?)value;
        }

        [Fact]
        public async Task GetMovesets_AnonymousUser_HidesBlockedAcceptanceStates()
        {
            AddMoveset(1, "Visible One");
            var blocked = AddMoveset(2, "Rejected One");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Visible One", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_AdminWithoutIncludeHidden_HidesBlockedAcceptanceStates()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            AddMoveset(1, "Visible One");
            var blocked = AddMoveset(2, "Rejected One");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController("admin-1");

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Visible One", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_AdminWithIncludeHidden_SeesBlockedAcceptanceStates()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            var blocked = AddMoveset(1, "Rejected One");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController("admin-1");

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null, includeHidden: true);

            Assert.Single(Unwrap(result));
        }

        [Fact]
        public async Task GetMovesets_AdminWithoutIncludeHidden_PrivateMovesetIsRedacted()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            AddMoveset(1, "Secret Name", isPrivate: true);

            var controller = CreateController("admin-1");

            var hidden = Unwrap(await controller.GetMovesets(null, null, null, null, null, null, null, null, null));
            Assert.Equal("???", Prop<string>(hidden[0], "ModdedCharName"));

            var shown = Unwrap(await controller.GetMovesets(null, null, null, null, null, null, null, null, null, includeHidden: true));
            Assert.Equal("Secret Name", Prop<string>(shown[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_NonAdminWithIncludeHidden_StillHidesBlocked()
        {
            SeedData.AddUser(_db.Context, "modder-1", userTypeId: UserTypes.Modder);
            var blocked = AddMoveset(1, "Rejected One");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController("modder-1");

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null, includeHidden: true);

            Assert.Empty(Unwrap(result));
        }

        [Fact]
        public async Task GetMovesets_ModderIdFilter_DoesNotExposeAnotherModdersBlockedMoveset()
        {
            var owner = SeedData.AddUser(_db.Context, "owner-1", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, owner.Id, "OwnerModder");
            var moveset = AddMoveset(1, "Their Rejected Moveset");
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = moveset.MovesetId, ModderId = 5, SortOrder = 0 });
            _db.Context.SaveChanges();
            SeedData.AddActionLog(_db.Context, moveset.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: owner.Id);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, modderId: 5, null, null, null, null, null, null);

            Assert.Empty(Unwrap(result));
        }

        [Fact]
        public async Task GetMovesets_OwnerModder_SeesOwnBlockedMoveset()
        {
            var owner = SeedData.AddUser(_db.Context, "owner-1", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, owner.Id, "OwnerModder");
            var moveset = AddMoveset(1, "My Rejected Moveset");
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = moveset.MovesetId, ModderId = 5, SortOrder = 0 });
            _db.Context.SaveChanges();
            SeedData.AddActionLog(_db.Context, moveset.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: owner.Id);

            var controller = CreateController(owner.Id);

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null);

            Assert.Single(Unwrap(result));
        }

        [Fact]
        public async Task GetMovesets_PrivateOnlyFilter_ReturnsOnlyPrivateMovesets()
        {
            AddMoveset(1, "Public", isPrivate: false);
            AddMoveset(2, "Private", isPrivate: true);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, privateOnly: true, null, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.True(Prop<bool?>(movesets[0], "PrivateMoveset"));
        }

        [Fact]
        public async Task GetMovesets_AdminPickOnlyFilter_ReturnsOnlyAdminPicks()
        {
            AddMoveset(1, "Regular", adminPick: false);
            AddMoveset(2, "Featured", adminPick: true);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, adminPickOnly: true, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Featured", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_AdminPickOnly_ExcludesPrivateMovesets()
        {
            AddMoveset(1, "Public pick", adminPick: true);
            AddMoveset(2, "Private pick", isPrivate: true, adminPick: true);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, adminPickOnly: true, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Public pick", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_UpdatedOnly_ReturnsPublicReleasedMovesetsWithAnUpdate()
        {
            var updatedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            var released = new DateOnly(2026, 1, 10);

            // Not an admin pick, so the filter can't depend on that flag.
            AddMoveset(1, "Updated", releaseDate: released).GameBananaUpdatedAt = updatedAt;
            AddMoveset(2, "Never updated", releaseDate: released);
            AddMoveset(3, "No release date").GameBananaUpdatedAt = updatedAt;
            AddMoveset(4, "Private", isPrivate: true, releaseDate: released).GameBananaUpdatedAt = updatedAt;
            _db.Context.SaveChanges();

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null, updatedOnly: true);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Updated", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesetsByGamebanana_MatchesExactModIdOnly()
        {
            AddMoveset(1, "Exact", modPageUrl: "https://gamebanana.com/mods/123");
            AddMoveset(2, "Longer id", modPageUrl: "https://gamebanana.com/mods/1234");
            AddMoveset(3, "No page");

            var controller = CreateController();

            var movesets = Unwrap(await controller.GetMovesetsByGamebanana(123));

            Assert.Single(movesets);
            Assert.Equal("Exact", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesetsByGamebanana_ToleratesTrailingSlashQueryAndCase()
        {
            AddMoveset(1, "Slash", modPageUrl: "https://gamebanana.com/mods/123/");
            AddMoveset(2, "Query", modPageUrl: "https://GameBanana.com/mods/123?tab=files");
            AddMoveset(3, "Other", modPageUrl: "https://gamebanana.com/mods/999");

            var controller = CreateController();

            var movesets = Unwrap(await controller.GetMovesetsByGamebanana(123));

            Assert.Equal(2, movesets.Count);
            Assert.Contains(movesets, m => Prop<string>(m, "ModdedCharName") == "Slash");
            Assert.Contains(movesets, m => Prop<string>(m, "ModdedCharName") == "Query");
        }

        [Fact]
        public async Task GetMovesetsByGamebanana_AnonymousUser_HidesBlockedMoveset()
        {
            var blocked = AddMoveset(1, "Rejected", modPageUrl: "https://gamebanana.com/mods/123");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController();

            var movesets = Unwrap(await controller.GetMovesetsByGamebanana(123));

            Assert.Empty(movesets);
        }

        [Fact]
        public async Task GetMovesetsByGamebanana_NoMatch_ReturnsEmptyList()
        {
            AddMoveset(1, "Other", modPageUrl: "https://gamebanana.com/mods/999");

            var controller = CreateController();

            var movesets = Unwrap(await controller.GetMovesetsByGamebanana(123));

            Assert.Empty(movesets);
        }

        [Fact]
        public async Task GetMovesets_BetaOnlyFilter_MatchesReleaseState4()
        {
            AddMoveset(1, "Released", releaseStateId: ReleaseStates.Released);
            AddMoveset(2, "InBeta", releaseStateId: ReleaseStates.OpenBeta);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, betaOnly: true);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("InBeta", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_UpcomingOnlyFilter_MatchesFutureReleaseDate()
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            AddMoveset(1, "Past", releaseDate: today.AddDays(-5));
            AddMoveset(2, "Future", releaseDate: today.AddDays(5));

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, null, upcomingOnly: true, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("Future", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_PrivateMoveset_NamesAreRedactedForNonOwners()
        {
            AddMoveset(1, "Secret Character", isPrivate: true);

            var controller = CreateController();

            var result = await controller.GetMovesets(null, null, null, null, null, null, null, null, null);

            var movesets = Unwrap(result);
            Assert.Single(movesets);
            Assert.Equal("???", Prop<string>(movesets[0], "ModdedCharName"));
        }

        [Fact]
        public async Task GetMovesets_ArticlesAndHooks_HiddenOnPrivateMovesetForNonOwners()
        {
            _db.Context.Articles.Add(new Article { ArticleId = 1, VanillaCharInternalName = "mario", ArticleName = "hat" });
            _db.Context.HookableStatuses.Add(new HookableStatus { HookableStatusId = HookableStatuses.Untested, Name = "Untested" });
            _db.Context.Hooks.Add(new Hook { HookId = 7, Offset = "1000", Description = "Hook", HookableStatusId = HookableStatuses.Untested });
            SeedData.AddUser(_db.Context, "owner-user", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, "owner-user", "Owner");
            AddMoveset(1, "Public", isPrivate: false);
            AddMoveset(2, "Secret", isPrivate: true);
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = 2, ModderId = 5, SortOrder = 0 });
            foreach (var id in new[] { 1, 2 })
            {
                _db.Context.MovesetArticles.Add(new MovesetArticle { MovesetId = id, ArticleId = 1, ModdedName = "hat" });
                _db.Context.MovesetHooks.Add(new MovesetHook { MovesetId = id, HookId = 7 });
            }
            _db.Context.SaveChanges();

            var stranger = Unwrap(await CreateController().GetMovesets(null, null, null, null, null, null, null, null, null));
            var owner = Unwrap(await CreateController("owner-user").GetMovesets(null, null, null, null, null, null, null, null, null));

            object ById(List<object> list, int id) => list.Single(m => Prop<int>(m, "MovesetId") == id);

            Assert.Equal(new[] { "mario_hat" }, Prop<IEnumerable<string>>(ById(stranger, 1), "ArticleNames"));
            Assert.Equal(new[] { 7 }, Prop<IEnumerable<int>>(ById(stranger, 1), "HookIds"));
            Assert.Null(Prop<IEnumerable<string>>(ById(stranger, 2), "ArticleNames"));
            Assert.Null(Prop<IEnumerable<int>>(ById(stranger, 2), "HookIds"));
            Assert.Equal(new[] { "mario_hat" }, Prop<IEnumerable<string>>(ById(owner, 2), "ArticleNames"));
            Assert.Equal(new[] { 7 }, Prop<IEnumerable<int>>(ById(owner, 2), "HookIds"));
        }

        [Fact]
        public async Task GetMoveset_PrivateMoveset_ReturnsNotFoundForStranger()
        {
            AddMoveset(1, "Secret", isPrivate: true);

            var controller = CreateController();

            var result = await controller.GetMoveset("1");

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task GetMoveset_RejectedMoveset_ForbidsNonOwnerNonAdmin()
        {
            var moveset = AddMoveset(1, "Rejected", isPrivate: false);
            SeedData.AddActionLog(_db.Context, moveset.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");

            var controller = CreateController();

            var result = await controller.GetMoveset("1");

            Assert.IsType<ForbidResult>(result.Result);
        }

        [Fact]
        public async Task GetMoveset_UnknownId_ReturnsNotFound()
        {
            var controller = CreateController();

            var result = await controller.GetMoveset("999");

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task GetMoveset_BySlottedId_FindsMoveset()
        {
            var moveset = AddMoveset(1, "SlotBased");
            moveset.SlottedId = "lloyd";
            _db.Context.SaveChanges();

            var controller = CreateController();

            var result = await controller.GetMoveset("lloyd");

            var ok = Assert.IsType<OkObjectResult>(result.Result);
            Assert.NotNull(ok.Value);
        }

        [Fact]
        public async Task GetMoveset_BySlottedId_IsCaseInsensitive()
        {
            var moveset = AddMoveset(1, "SlotBased");
            moveset.SlottedId = "Lloyd";
            _db.Context.SaveChanges();

            var controller = CreateController();

            var result = await controller.GetMoveset("lloyd");

            var ok = Assert.IsType<OkObjectResult>(result.Result);
            Assert.NotNull(ok.Value);
        }

        [Fact]
        public async Task PatchMovesetImages_OwnerModder_FillsEmptyFields()
        {
            var owner = SeedData.AddUser(_db.Context, "owner-1", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, owner.Id, "OwnerModder");
            var moveset = AddMoveset(1, "New Moveset");
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = moveset.MovesetId, ModderId = 5, SortOrder = 0 });
            _db.Context.SaveChanges();
            var controller = CreateController(owner.Id);

            var result = await controller.PatchMovesetImages(1, new Models.DTOs.MovesetImagesDto
            {
                ThumbhImageUrl = "/uploads/thumb.png",
                MovesetHeroImageUrl = "/uploads/hero.png"
            });

            Assert.IsType<NoContentResult>(result);
            var updated = await _db.Context.Movesets.FindAsync(1);
            Assert.Equal("/uploads/thumb.png", updated!.ThumbhImageUrl);
            Assert.Equal("/uploads/hero.png", updated.MovesetHeroImageUrl);
            Assert.Empty(_db.Context.ActionLogs);
        }

        [Fact]
        public async Task PatchMovesetImages_AlreadySet_ReturnsConflict()
        {
            var owner = SeedData.AddUser(_db.Context, "owner-1", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, owner.Id, "OwnerModder");
            var moveset = AddMoveset(1, "New Moveset");
            moveset.ThumbhImageUrl = "/uploads/existing.png";
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = moveset.MovesetId, ModderId = 5, SortOrder = 0 });
            _db.Context.SaveChanges();
            var controller = CreateController(owner.Id);

            var result = await controller.PatchMovesetImages(1, new Models.DTOs.MovesetImagesDto { ThumbhImageUrl = "/uploads/new.png" });

            Assert.IsType<ConflictObjectResult>(result);
        }

        [Fact]
        public async Task PatchMovesetImages_NonOwningModder_ReturnsForbid()
        {
            var owner = SeedData.AddUser(_db.Context, "owner-1", userTypeId: UserTypes.Modder, modderId: 5);
            SeedData.AddModder(_db.Context, 5, owner.Id, "OwnerModder");
            var other = SeedData.AddUser(_db.Context, "other-1", userTypeId: UserTypes.Modder, modderId: 6);
            SeedData.AddModder(_db.Context, 6, other.Id, "OtherModder");
            var moveset = AddMoveset(1, "New Moveset");
            _db.Context.MovesetModders.Add(new MovesetModder { MovesetId = moveset.MovesetId, ModderId = 5, SortOrder = 0 });
            _db.Context.SaveChanges();
            var controller = CreateController(other.Id);

            var result = await controller.PatchMovesetImages(1, new Models.DTOs.MovesetImagesDto { ThumbhImageUrl = "/uploads/new.png" });

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task DeleteMoveset_NonAdmin_ReturnsForbid()
        {
            SeedData.AddUser(_db.Context, "user-1", userTypeId: UserTypes.User);
            AddMoveset(1, "Test");
            var controller = CreateController("user-1");

            var result = await controller.DeleteMoveset(1);

            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task DeleteMoveset_UnknownId_ReturnsNotFound()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            var controller = CreateController("admin-1");

            var result = await controller.DeleteMoveset(999);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task DeleteMoveset_Admin_RemovesMoveset()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            AddMoveset(1, "Test");
            var controller = CreateController("admin-1");

            var result = await controller.DeleteMoveset(1);

            Assert.IsType<NoContentResult>(result);
            Assert.Null(await _db.Context.Movesets.FindAsync(1));
        }

        [Fact]
        public async Task DeleteMoveset_WithCompatibilityReports_RemovesReportsToo()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            SeedData.AddUser(_db.Context, "reporter-1", userTypeId: UserTypes.User);
            AddMoveset(1, "First");
            AddMoveset(2, "Second");
            _db.Context.CompatibilityReports.Add(new CompatibilityReport
            {
                MovesetId1 = 1,
                MovesetId2 = 2,
                UserId = "reporter-1",
                IsCompatible = true,
                CreatedAt = DateTime.UtcNow,
            });
            _db.Context.SaveChanges();

            var controller = CreateController("admin-1");

            var result = await controller.DeleteMoveset(1);

            Assert.IsType<NoContentResult>(result);
            Assert.Null(await _db.Context.Movesets.FindAsync(1));
            Assert.Empty(_db.Context.CompatibilityReports);
            // The other moveset in the pairing survives, only its report row is gone.
            Assert.NotNull(await _db.Context.Movesets.FindAsync(2));
        }

        [Fact]
        public async Task SearchMovesets_CaseInsensitiveMatch_ReturnsSlottedIdAndMovesetId()
        {
            AddMoveset(1, "Lloyd Irving");

            var controller = CreateController();
            var result = await controller.SearchMovesets("lloyd");

            var ok = Assert.IsType<OkObjectResult>(result.Result);
            var results = ((IEnumerable<object>)ok.Value!).ToList();
            var item = Assert.Single(results);
            Assert.Equal(1, Prop<int>(item, "MovesetId"));
            Assert.Equal(SlottedIdFor(1), Prop<string>(item, "SlottedId"));
            Assert.Equal("Lloyd Irving", Prop<string>(item, "Name"));
        }

        [Fact]
        public async Task SearchMovesets_ExcludesBlockedAndPrivateMovesets()
        {
            AddMoveset(1, "Visible Match");
            var blocked = AddMoveset(2, "Blocked Match");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");
            var privateMoveset = AddMoveset(3, "Private Match", isPrivate: true);

            var controller = CreateController();
            var result = await controller.SearchMovesets("match");

            var ok = Assert.IsType<OkObjectResult>(result.Result);
            var results = ((IEnumerable<object>)ok.Value!).ToList();
            var item = Assert.Single(results);
            Assert.Equal("Visible Match", Prop<string>(item, "Name"));
        }

        [Fact]
        public async Task SearchMovesets_AdminSeesBlockedAndPrivateOnlyWithIncludeHidden()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            var blocked = AddMoveset(1, "Blocked Match");
            SeedData.AddActionLog(_db.Context, blocked.MovesetId, acceptanceStateId: AcceptanceStates.Rejected, DateTime.UtcNow, userId: "log-author");
            AddMoveset(2, "Private Match", isPrivate: true);

            var controller = CreateController("admin-1");

            var hidden = Assert.IsType<OkObjectResult>((await controller.SearchMovesets("match")).Result);
            Assert.Empty((IEnumerable<object>)hidden.Value!);

            var shown = Assert.IsType<OkObjectResult>((await controller.SearchMovesets("match", includeHidden: true)).Result);
            Assert.Equal(2, ((IEnumerable<object>)shown.Value!).Count());
        }

        [Fact]
        public async Task SearchMovesets_NoQuery_ReturnsEmpty()
        {
            AddMoveset(1, "Something");

            var controller = CreateController();
            var result = await controller.SearchMovesets("");

            var ok = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Empty((IEnumerable<object>)ok.Value!);
        }
    }
}
