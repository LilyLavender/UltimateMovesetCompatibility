using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class CompatibilityControllerTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        public CompatibilityControllerTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.VanillaChars.Add(new VanillaChar { VanillaCharInternalName = "luigi", DisplayName = "Luigi" });
            _db.Context.SaveChanges();
        }

        public void Dispose() => _db.Dispose();

        private CompatibilityController CreateController(string? currentUserId = null)
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new CompatibilityController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private Moveset AddMoveset(int id, string slottedId, string vanillaCharInternalName = "mario", int? slotsStart = null, int? slotsEnd = null, bool isSlottable = true)
        {
            var moveset = new Moveset
            {
                IsSlottable = isSlottable,
                MovesetId = id,
                ModdedCharName = $"Char{id}",
                VanillaCharInternalName = vanillaCharInternalName,
                SlottedId = slottedId,
                SlotsStart = slotsStart,
                SlotsEnd = slotsEnd,
                ReleaseStateId = ReleaseStates.Released
            };
            _db.Context.Movesets.Add(moveset);
            _db.Context.SaveChanges();
            return moveset;
        }

        private HookableStatus AddHookableStatus(int id, string name)
        {
            var status = new HookableStatus { HookableStatusId = id, Name = name };
            _db.Context.HookableStatuses.Add(status);
            _db.Context.SaveChanges();
            return status;
        }

        private Hook AddHook(int id, int hookableStatusId)
        {
            var hook = new Hook { HookId = id, Offset = $"0x{id}", Description = "Test hook", HookableStatusId = hookableStatusId };
            _db.Context.Hooks.Add(hook);
            _db.Context.SaveChanges();
            return hook;
        }

        private void AttachHook(int movesetId, int hookId)
        {
            _db.Context.MovesetHooks.Add(new MovesetHook { MovesetId = movesetId, HookId = hookId, SortOrder = 0 });
            _db.Context.SaveChanges();
        }

        private Article AddArticle(int id, string vanillaCharInternalName)
        {
            var article = new Article { ArticleId = id, VanillaCharInternalName = vanillaCharInternalName, ArticleName = "TestArticle" };
            _db.Context.Articles.Add(article);
            _db.Context.SaveChanges();
            return article;
        }

        private void AttachArticle(int movesetId, int articleId)
        {
            _db.Context.MovesetArticles.Add(new MovesetArticle { MovesetId = movesetId, ArticleId = articleId, ModdedName = "Cape", SortOrder = 0 });
            _db.Context.SaveChanges();
        }

        [Fact]
        public async Task PredictCompatibility_HookUsableMoreThanOnce_ReturnsWarning()
        {
            var status = AddHookableStatus(HookableStatuses.MoreThanOnce, "Can be hooked more than once");
            var hook = AddHook(1, status.HookableStatusId);
            var a = AddMoveset(1, "aone");
            var b = AddMoveset(2, "btwo");
            AttachHook(a.MovesetId, hook.HookId);
            AttachHook(b.MovesetId, hook.HookId);

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var body = ok.Value!;
            var pairs = (System.Collections.IEnumerable)body.GetType().GetProperty("Pairs")!.GetValue(body)!;
            var pair = pairs.Cast<object>().Single();
            Assert.Equal("warning", pair.GetType().GetProperty("Severity")!.GetValue(pair));
        }

        [Fact]
        public async Task PredictCompatibility_HookOnceOnly_ReturnsIncompatible()
        {
            var status = AddHookableStatus(HookableStatuses.OnlyOnce, "Can only be hooked once");
            var hook = AddHook(1, status.HookableStatusId);
            var a = AddMoveset(1, "aone");
            var b = AddMoveset(2, "btwo");
            AttachHook(a.MovesetId, hook.HookId);
            AttachHook(b.MovesetId, hook.HookId);

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("incompatible", overall);
        }

        [Fact]
        public async Task PredictCompatibility_UntestedHook_ReturnsPredictedIncompat()
        {
            var status = AddHookableStatus(HookableStatuses.Untested, "Untested");
            var hook = AddHook(1, status.HookableStatusId);
            var a = AddMoveset(1, "aone");
            var b = AddMoveset(2, "btwo");
            AttachHook(a.MovesetId, hook.HookId);
            AttachHook(b.MovesetId, hook.HookId);

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("predicted-incompat", overall);
        }

        private static PredictRequestDto PredictBody(string json) =>
            System.Text.Json.JsonSerializer.Deserialize<PredictRequestDto>(json)!;

        [Fact]
        public async Task PredictBatch_TakesIdsAndSlottedIds_AndDescribesTheConflicts()
        {
            var status = AddHookableStatus(HookableStatuses.OnlyOnce, "Can only be hooked once");
            var hook = AddHook(1, status.HookableStatusId);
            var article = AddArticle(1, "mario");
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo");
            foreach (var id in new[] { 1, 2 })
            {
                AttachHook(id, hook.HookId);
                AttachArticle(id, article.ArticleId);
            }

            var result = await CreateController().PredictCompatibilityBatch(PredictBody("{\"Movesets\":[1,\"BTWO\"]}"));

            var ok = Assert.IsType<OkObjectResult>(result);
            var pair = ((System.Collections.IEnumerable)Read<object>(ok.Value!, "Pairs")).Cast<object>().Single();
            var hooks = ((System.Collections.IEnumerable)Read<object>(pair, "ConflictingHooks")).Cast<object>().ToList();
            Assert.Equal(hook.Offset, Read<string>(Assert.Single(hooks), "Offset"));
            var articles = ((System.Collections.IEnumerable)Read<object>(pair, "ConflictingArticles")).Cast<object>().ToList();
            Assert.Equal("mario_TestArticle", Read<string>(Assert.Single(articles), "Name"));
        }

        private void AddConstant(int movesetId, string value, int kind = ConstantKinds.Flag)
        {
            _db.Context.MovesetConstants.Add(new MovesetConstant { MovesetId = movesetId, Value = value, Kind = kind });
            _db.Context.SaveChanges();
        }

        private async Task<object> PredictPair()
        {
            var ok = Assert.IsType<OkObjectResult>(await CreateController().PredictCompatibility("1,2"));
            return ((System.Collections.IEnumerable)Read<object>(ok.Value!, "Pairs")).Cast<object>().Single();
        }

        [Fact]
        public async Task Predict_SharedConstant_IsAWarning_AndNamesIt()
        {
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo", "luigi");
            AddConstant(1, "1F", ConstantKinds.Status);
            AddConstant(1, "20");
            AddConstant(2, "1F", ConstantKinds.Status);

            var pair = await PredictPair();

            Assert.Equal("warning", Read<string>(pair, "Severity"));
            var constants = ((System.Collections.IEnumerable)Read<object>(pair, "ConflictingConstants")).Cast<object>().ToList();
            var shared = Assert.Single(constants);
            Assert.Equal("1F", Read<string>(shared, "Value"));
            Assert.Equal(ConstantKinds.Status, Read<int>(shared, "Kind"));
        }

        [Fact]
        public async Task Predict_SameValueUnderTwoKinds_IsNotShared()
        {
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo", "luigi");
            AddConstant(1, "400", ConstantKinds.Float);
            AddConstant(2, "400", ConstantKinds.Status);

            var pair = await PredictPair();

            Assert.Equal("compatible", Read<string>(pair, "Severity"));
            Assert.Empty((System.Collections.IEnumerable)Read<object>(pair, "ConflictingConstants"));
        }

        [Theory]
        [InlineData(true, true, "both", "warning")]
        [InlineData(true, false, "one", "compatible")]
        [InlineData(false, null, null, "compatible")]
        public async Task Predict_GlobalOpff_WarnsOnlyWhenBothHaveIt(bool? first, bool? second, string? expected, string severity)
        {
            AddMoveset(1, "aone").HasGlobalOpff = first;
            AddMoveset(2, "btwo", "luigi").HasGlobalOpff = second;
            _db.Context.SaveChanges();

            var pair = await PredictPair();

            Assert.Equal(expected, Read<string?>(pair, "GlobalOpff"));
            Assert.Equal(severity, Read<string>(pair, "Severity"));
        }

        [Fact]
        public async Task PredictBatch_LimitsAreItsOwn()
        {
            for (var id = 1; id <= 11; id++) AddMoveset(id, $"m{id}");
            var eleven = string.Join(",", Enumerable.Range(1, 11));
            var controller = CreateController();

            Assert.IsType<BadRequestObjectResult>(await controller.PredictCompatibility(eleven));
            Assert.IsType<OkObjectResult>(await controller.PredictCompatibilityBatch(PredictBody($"{{\"Movesets\":[{eleven}]}}")));
            Assert.IsType<BadRequestObjectResult>(await controller.PredictCompatibilityBatch(
                PredictBody($"{{\"Movesets\":[{string.Join(",", Enumerable.Range(1, 51))}]}}")));
            Assert.IsType<BadRequestObjectResult>(await controller.PredictCompatibilityBatch(PredictBody("{\"Movesets\":[1]}")));
        }

        private void AddVote(int a, int b, string userId, bool compatible)
        {
            _db.Context.CompatibilityReports.Add(new CompatibilityReport
            {
                MovesetId1 = a, MovesetId2 = b, UserId = userId, IsCompatible = compatible, CreatedAt = DateTime.UtcNow
            });
            _db.Context.SaveChanges();
        }

        private void SeedVotes()
        {
            SeedData.AddUser(_db.Context, "admin-1", userTypeId: UserTypes.Admin);
            SeedData.AddUser(_db.Context, "user-1", userTypeId: UserTypes.User);
            SeedData.AddUser(_db.Context, "user-2", userTypeId: UserTypes.User);
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo");
            AddMoveset(3, "cthree");
            AddVote(1, 2, "user-1", compatible: true);
            AddVote(1, 3, "user-1", compatible: false);
            AddVote(1, 3, "user-2", compatible: false);
            AddVote(1, 3, "admin-1", compatible: true);
        }

        private static T Read<T>(object source, string name) => (T)source.GetType().GetProperty(name)!.GetValue(source)!;

        [Fact]
        public async Task AdminPairs_NonAdmin_ReturnsForbid()
        {
            SeedVotes();
            var controller = CreateController("user-1");

            Assert.IsType<ForbidResult>(await controller.GetVotedPairs());
            Assert.IsType<ForbidResult>(await controller.RemoveIncompatibleVotes("1", "3"));
            Assert.Equal(4, _db.Context.CompatibilityReports.Count());
        }

        [Fact]
        public async Task AdminPairs_ListsEveryVotedPair_MostVotedFirst()
        {
            SeedVotes();

            var ok = Assert.IsType<OkObjectResult>(await CreateController("admin-1").GetVotedPairs());

            var pairs = ((System.Collections.IEnumerable)ok.Value!).Cast<object>().ToList();
            Assert.Equal(2, pairs.Count);
            Assert.Equal("cthree", Read<string>(Read<object>(pairs[0], "Moveset2"), "SlottedId"));
            Assert.Equal(1, Read<int>(pairs[0], "CompatibleCount"));
            Assert.Equal(2, Read<int>(pairs[0], "IncompatibleCount"));
            var voters = ((System.Collections.IEnumerable)Read<object>(pairs[0], "IncompatibleVotes")).Cast<object>().ToList();
            Assert.Equal(2, voters.Count);
            var compatibleVoters = ((System.Collections.IEnumerable)Read<object>(pairs[0], "CompatibleVotes")).Cast<object>().ToList();
            Assert.Single(compatibleVoters);
            Assert.Equal(0, Read<int>(pairs[1], "IncompatibleCount"));
        }

        [Fact]
        public async Task RemoveIncompatibleVotes_ClearsOnlyThatPairsNotCompatibleVotes()
        {
            SeedVotes();

            var ok = Assert.IsType<OkObjectResult>(await CreateController("admin-1").RemoveIncompatibleVotes("cthree", "1"));

            Assert.Equal(2, Read<int>(ok.Value!, "Removed"));
            Assert.Equal(2, _db.Context.CompatibilityReports.Count());
            Assert.All(_db.Context.CompatibilityReports, r => Assert.True(r.IsCompatible));
        }

        [Fact]
        public async Task RemoveIncompatibleVotes_UnknownMoveset_ReturnsNotFound()
        {
            SeedVotes();

            Assert.IsType<NotFoundObjectResult>(await CreateController("admin-1").RemoveIncompatibleVotes("1", "nope"));
        }

        private static (string overall, string? slotConflict) ReadPrediction(IActionResult result)
        {
            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = (string)ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value)!;
            var pairs = (System.Collections.IEnumerable)ok.Value.GetType().GetProperty("Pairs")!.GetValue(ok.Value)!;
            var pair = pairs.Cast<object>().Single();
            return (overall, (string?)pair.GetType().GetProperty("SlotConflict")!.GetValue(pair));
        }

        [Theory]
        [InlineData(false, false, "incompatible", "fixed")]
        [InlineData(false, true, "warning", "reslot")]
        [InlineData(true, false, "warning", "reslot")]
        [InlineData(true, true, "compatible", null)]
        public async Task PredictCompatibility_OverlappingSlotsSameChar_FollowsSlottability(
            bool aSlottable, bool bSlottable, string expected, string? expectedConflict)
        {
            AddMoveset(1, "aone", "mario", slotsStart: 8, slotsEnd: 15, isSlottable: aSlottable);
            AddMoveset(2, "btwo", "mario", slotsStart: 12, slotsEnd: 19, isSlottable: bSlottable);

            var (overall, slotConflict) = ReadPrediction(await CreateController().PredictCompatibility("1,2"));

            Assert.Equal(expected, overall);
            Assert.Equal(expectedConflict, slotConflict);
        }

        [Fact]
        public async Task PredictCompatibility_FixedSlots_NoClashAcrossCharactersOrApartSlots()
        {
            AddMoveset(1, "aone", "mario", slotsStart: 8, slotsEnd: 15, isSlottable: false);
            AddMoveset(2, "btwo", "luigi", slotsStart: 8, slotsEnd: 15, isSlottable: false);
            AddMoveset(3, "cthree", "mario", slotsStart: 16, slotsEnd: 23, isSlottable: false);
            var controller = CreateController();

            Assert.Equal("compatible", ReadPrediction(await controller.PredictCompatibility("1,2")).overall);
            Assert.Equal("compatible", ReadPrediction(await controller.PredictCompatibility("1,3")).overall);
        }

        [Fact]
        public async Task PredictCompatibility_SameArticleSameChar_ReturnsIncompatible()
        {
            var article = AddArticle(1, "mario");
            var a = AddMoveset(1, "aone", "mario");
            var b = AddMoveset(2, "btwo", "mario");
            AttachArticle(a.MovesetId, article.ArticleId);
            AttachArticle(b.MovesetId, article.ArticleId);

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("incompatible", overall);
        }

        [Fact]
        public async Task PredictCompatibility_SameArticleDifferentCharOverlappingSlots_ReturnsWarning()
        {
            var article = AddArticle(1, "mario");
            var a = AddMoveset(1, "aone", "mario", slotsStart: 0, slotsEnd: 5);
            var b = AddMoveset(2, "btwo", "luigi", slotsStart: 3, slotsEnd: 8);
            AttachArticle(a.MovesetId, article.ArticleId);
            AttachArticle(b.MovesetId, article.ArticleId);

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("warning", overall);
        }

        [Fact]
        public async Task PredictCompatibility_NoConflicts_ReturnsCompatible()
        {
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo");

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,2");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("compatible", overall);
        }

        [Fact]
        public async Task PredictCompatibility_AcceptsSlottedIdsInsteadOfMovesetIds()
        {
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo");

            var controller = CreateController();
            var result = await controller.PredictCompatibility("aone,btwo");

            var ok = Assert.IsType<OkObjectResult>(result);
            var overall = ok.Value!.GetType().GetProperty("OverallSeverity")!.GetValue(ok.Value);
            Assert.Equal("compatible", overall);
        }

        [Fact]
        public async Task PredictCompatibility_UnknownMoveset_ReturnsNotFound()
        {
            AddMoveset(1, "aone");

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1,999");

            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task PredictCompatibility_TooManyMovesets_ReturnsBadRequest()
        {
            for (int i = 1; i <= 11; i++)
                AddMoveset(i, $"slot{(char)('a' + i)}");

            var controller = CreateController();
            var ids = string.Join(",", Enumerable.Range(1, 11));
            var result = await controller.PredictCompatibility(ids);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task PredictCompatibility_FewerThanTwoMovesets_ReturnsBadRequest()
        {
            AddMoveset(1, "aone");

            var controller = CreateController();
            var result = await controller.PredictCompatibility("1");

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task GetReports_AcceptsSlottedIds()
        {
            AddMoveset(1, "aone");
            AddMoveset(2, "btwo");

            var controller = CreateController();
            var result = await controller.GetReports("aone", "btwo");

            Assert.IsType<OkObjectResult>(result);
        }

        [Fact]
        public async Task GetReports_UnknownMoveset_ReturnsNotFound()
        {
            AddMoveset(1, "aone");

            var controller = CreateController();
            var result = await controller.GetReports("aone", "nonexistent");

            Assert.IsType<NotFoundObjectResult>(result);
        }
    }
}
