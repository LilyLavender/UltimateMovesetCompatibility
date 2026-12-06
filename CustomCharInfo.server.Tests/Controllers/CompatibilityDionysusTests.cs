using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    // All predictor Dionysus rules
    public class CompatibilityDionysusTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int HookId = 1;
        private const int ArticleId = 1;

        public CompatibilityDionysusTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.VanillaChars.Add(new VanillaChar { VanillaCharInternalName = "luigi", DisplayName = "Luigi" });
            _db.Context.HookableStatuses.Add(new HookableStatus { HookableStatusId = HookableStatuses.MoreThanOnce, Name = "More than once" });
            _db.Context.Hooks.Add(new Hook { HookId = HookId, Offset = "af9350", Description = "On attack", HookableStatusId = HookableStatuses.MoreThanOnce });
            _db.Context.Articles.Add(new Article { ArticleId = ArticleId, VanillaCharInternalName = "luigi", ArticleName = "fireball" });
            _db.Context.Articles.Add(new Article { ArticleId = 2, VanillaCharInternalName = "luigi", ArticleName = "obakyumu" });
            _db.Context.SaveChanges();
        }

        public void Dispose() => _db.Dispose();

        private CompatibilityController CreateController()
        {
            var userManager = MockUserManagerFactory.Create(null, _db.Context.Users);
            var controller = new CompatibilityController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private void AddMoveset(int id, int mode, bool isSlottable = true)
        {
            bool dionysusOnly = mode == DionysusModes.DionysusOnly;
            _db.Context.Movesets.Add(new Moveset
            {
                MovesetId = id,
                ModdedCharName = $"Char{id}",
                VanillaCharInternalName = "mario",
                SlottedId = id == 1 ? "aone" : "btwo",
                SlotsStart = dionysusOnly ? null : 8,
                SlotsEnd = dionysusOnly ? null : 15,
                IsSlottable = isSlottable,
                DionysusMode = mode,
                DionysusSlotCount = mode == DionysusModes.NonDionysusOnly ? null : 8,
                ReleaseStateId = ReleaseStates.Released
            });
            _db.Context.SaveChanges();
        }

        private void AttachHook(int movesetId, int edition = Editions.Both, bool slotHook = false)
        {
            _db.Context.MovesetHooks.Add(new MovesetHook { MovesetId = movesetId, HookId = HookId, Edition = edition, SlotHookUnderDionysus = slotHook });
            _db.Context.SaveChanges();
        }

        private void AttachArticle(int movesetId, string moddedName, int articleId = ArticleId, int edition = Editions.Both)
        {
            _db.Context.MovesetArticles.Add(new MovesetArticle { MovesetId = movesetId, ArticleId = articleId, ModdedName = moddedName, Edition = edition });
            _db.Context.SaveChanges();
        }

        private static T Read<T>(object source, string name) => (T)source.GetType().GetProperty(name)!.GetValue(source)!;

        private async Task<object> PredictPair(bool dionysus)
        {
            var ok = Assert.IsType<OkObjectResult>(await CreateController().PredictCompatibility("1,2", dionysus));
            Assert.Equal(dionysus, Read<bool>(ok.Value!, "Dionysus"));
            return ((System.Collections.IEnumerable)Read<object>(ok.Value!, "Pairs")).Cast<object>().Single();
        }

        private static string Severity(object pair) => Read<string>(pair, "Severity");

        private static object First(object pair, string list) =>
            ((System.Collections.IEnumerable)Read<object>(pair, list)).Cast<object>().First();

        [Fact]
        public async Task TwoFixedMovesetsOnTheSameSlots_ClashOnlyWithoutDionysus()
        {
            AddMoveset(1, DionysusModes.Both, isSlottable: false);
            AddMoveset(2, DionysusModes.NonDionysusOnly, isSlottable: false);

            var without = await PredictPair(dionysus: false);
            Assert.Equal("incompatible", Severity(without));
            Assert.Equal("non-dionysus", Read<string>(without, "Edition1"));

            var with = await PredictPair(dionysus: true);
            Assert.Equal("compatible", Severity(with));
            Assert.Null(with.GetType().GetProperty("SlotConflict")!.GetValue(with));
            Assert.Equal("dionysus", Read<string>(with, "Edition1"));
            Assert.Equal("non-dionysus", Read<string>(with, "Edition2"));
        }

        [Fact]
        public async Task ADionysusOnlyMoveset_UsesItsDionysusRelease_AndIsNamedWhenDionysusIsOff()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.NonDionysusOnly);

            var without = await PredictPair(dionysus: false);
            Assert.Equal("dionysus", Read<string>(without, "Edition1"));
            Assert.Equal(new List<int> { 1 }, Read<List<int>>(without, "RequiresDionysus"));

            var with = await PredictPair(dionysus: true);
            Assert.Empty(Read<List<int>>(with, "RequiresDionysus"));
        }

        [Fact]
        public async Task SharedArticle_IsIgnored_WhenEitherSideIsADionysusRelease()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.NonDionysusOnly);
            AttachArticle(1, "beam");
            AttachArticle(2, "beam");

            Assert.Equal("compatible", Severity(await PredictPair(dionysus: true)));
        }

        [Fact]
        public async Task TwoDionysusReleasesOnOneBase_ClashOnTheSameModdedArticleName()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.DionysusOnly);
            AttachArticle(1, "Beam");
            AttachArticle(2, "beam", articleId: 2);

            var pair = await PredictPair(dionysus: true);

            Assert.Equal("incompatible", Severity(pair));
            Assert.True(Read<bool>(First(pair, "ConflictingArticles"), "SameModdedName"));
        }

        [Fact]
        public async Task TwoDionysusReleasesOnOneBase_ShareAnArticleUnderDifferentNames()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.DionysusOnly);
            AttachArticle(1, "beam");
            AttachArticle(2, "bolt");

            Assert.Equal("compatible", Severity(await PredictPair(dionysus: true)));
        }

        [Fact]
        public async Task TwoSlotHooks_OnTheSameHook_AreIgnored()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.Both);
            AttachHook(1, slotHook: true);
            AttachHook(2, slotHook: true);

            Assert.Equal("compatible", Severity(await PredictPair(dionysus: true)));
        }

        [Fact]
        public async Task ASlotHook_BesideARawHook_IsIncompatible_WhateverTheHookableStatus()
        {
            AddMoveset(1, DionysusModes.DionysusOnly);
            AddMoveset(2, DionysusModes.NonDionysusOnly);
            AttachHook(1, slotHook: true);
            AttachHook(2);

            var pair = await PredictPair(dionysus: true);

            Assert.Equal("incompatible", Severity(pair));
            Assert.True(Read<bool>(First(pair, "ConflictingHooks"), "SlotHookClash"));
        }

        [Fact]
        public async Task ASlotHookFlag_CountsOnlyInTheDionysusRelease()
        {
            AddMoveset(1, DionysusModes.Both);
            AddMoveset(2, DionysusModes.Both);
            AttachHook(1, slotHook: true);
            AttachHook(2, slotHook: true);

            var pair = await PredictPair(dionysus: false);

            Assert.Equal("warning", Severity(pair));
            Assert.False(Read<bool>(First(pair, "ConflictingHooks"), "SlotHookClash"));
        }

        [Fact]
        public async Task RowsOfTheOtherRelease_AreLeftOut()
        {
            AddMoveset(1, DionysusModes.Both);
            AddMoveset(2, DionysusModes.NonDionysusOnly);
            AttachHook(1, edition: Editions.NonDionysusOnly);
            AttachHook(2);

            Assert.Equal("warning", Severity(await PredictPair(dionysus: false)));
            Assert.Equal("compatible", Severity(await PredictPair(dionysus: true)));
        }

        [Fact]
        public async Task PostBody_TakesTheDionysusFlag()
        {
            AddMoveset(1, DionysusModes.Both, isSlottable: false);
            AddMoveset(2, DionysusModes.NonDionysusOnly, isSlottable: false);
            var body = System.Text.Json.JsonSerializer.Deserialize<PredictRequestDto>("{\"Movesets\":[1,2],\"Dionysus\":true}")!;

            var ok = Assert.IsType<OkObjectResult>(await CreateController().PredictCompatibilityBatch(body));

            Assert.Equal("compatible", Read<string>(ok.Value!, "OverallSeverity"));
        }
    }
}
