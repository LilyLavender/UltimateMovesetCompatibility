using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    // Predictor rules for vtable identity matching and hook methods, plus the method check on moveset writes.
    public class CompatibilityVtableTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        private const int SlotId = 1;
        private const int OtherSlotId = 2;

        // Hook 1 has only an offset. Hooks 2 and 3 share one kind and slot; 2 also has an offset and tolerates many users.
        private const int OffsetOnlyHook = 1;
        private const int PatchedVtableHook = 2;
        private const int SlotOnlyHook = 3;
        private const int OtherSlotHook = 4;
        private const int OtherKindHook = 5;

        public CompatibilityVtableTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.VanillaChars.Add(new VanillaChar { VanillaCharInternalName = "luigi", DisplayName = "Luigi" });
            _db.Context.HookableStatuses.AddRange(
                new HookableStatus { HookableStatusId = HookableStatuses.Untested, Name = "Untested" },
                new HookableStatus { HookableStatusId = HookableStatuses.OnlyOnce, Name = "Only once" },
                new HookableStatus { HookableStatusId = HookableStatuses.MoreThanOnce, Name = "More than once" });
            _db.Context.VtableSlots.AddRange(
                new VtableSlot { VtableSlotId = SlotId, Target = VtableTargets.Fighter, SlotIndex = 13, Name = "OnFrame5" },
                new VtableSlot { VtableSlotId = OtherSlotId, Target = VtableTargets.Fighter, SlotIndex = 36, Name = "OnAttack" });
            _db.Context.Hooks.AddRange(
                new Hook { HookId = OffsetOnlyHook, Offset = "af9350", Description = "Offset only", HookableStatusId = HookableStatuses.MoreThanOnce },
                new Hook { HookId = PatchedVtableHook, Offset = "b00000", VtableSlotId = SlotId, VanillaCharInternalName = "mario", Description = "Mario frame, patched", HookableStatusId = HookableStatuses.MoreThanOnce },
                new Hook { HookId = SlotOnlyHook, VtableSlotId = SlotId, VanillaCharInternalName = "mario", Description = "Mario frame", HookableStatusId = HookableStatuses.OnlyOnce },
                new Hook { HookId = OtherSlotHook, VtableSlotId = OtherSlotId, VanillaCharInternalName = "mario", Description = "Mario attack", HookableStatusId = HookableStatuses.OnlyOnce },
                new Hook { HookId = OtherKindHook, VtableSlotId = SlotId, VanillaCharInternalName = "luigi", Description = "Luigi frame", HookableStatusId = HookableStatuses.OnlyOnce });
            _db.Context.Series.Add(new Series { SeriesId = 1, SeriesName = "Test Series" });
            _db.Context.SaveChanges();
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder, 5);
            SeedData.AddModder(_db.Context, 5, "modder-1", "Modder");
        }

        public void Dispose() => _db.Dispose();

        private CompatibilityController CreateController()
        {
            var userManager = MockUserManagerFactory.Create(null, _db.Context.Users);
            var controller = new CompatibilityController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        // Two movesets on different fighters and slots, so only their hooks can clash.
        private void AddMoveset(int id, int hookId, int method)
        {
            _db.Context.Movesets.Add(new Moveset
            {
                MovesetId = id,
                ModdedCharName = $"Char{id}",
                VanillaCharInternalName = id == 1 ? "mario" : "luigi",
                SlottedId = id == 1 ? "aone" : "btwo",
                SlotsStart = 8,
                SlotsEnd = 15,
                IsSlottable = true,
                DionysusMode = DionysusModes.NonDionysusOnly,
                ReleaseStateId = ReleaseStates.Released
            });
            _db.Context.MovesetHooks.Add(new MovesetHook { MovesetId = id, HookId = hookId, Method = method });
            _db.Context.SaveChanges();
        }

        private static T Read<T>(object source, string name) => (T)source.GetType().GetProperty(name)!.GetValue(source)!;

        private async Task<object> PredictPair()
        {
            var ok = Assert.IsType<OkObjectResult>(await CreateController().PredictCompatibility("1,2"));
            return ((System.Collections.IEnumerable)Read<object>(ok.Value!, "Pairs")).Cast<object>().Single();
        }

        private static string Severity(object pair) => Read<string>(pair, "Severity");

        private static object OnlyHook(object pair) =>
            Assert.Single(((System.Collections.IEnumerable)Read<object>(pair, "ConflictingHooks")).Cast<object>());

        [Fact]
        public async Task DifferentRowsOnTheSameKindAndSlot_Match_AndTheStricterStatusApplies()
        {
            AddMoveset(1, PatchedVtableHook, HookMethods.OffsetPatch);
            AddMoveset(2, SlotOnlyHook, HookMethods.SmashlineKind);

            var pair = await PredictPair();

            Assert.Equal("incompatible", Severity(pair));
            Assert.Equal(new List<int> { PatchedVtableHook, SlotOnlyHook }, Read<List<int>>(pair, "ConflictingHookIds"));
            var hook = OnlyHook(pair);
            Assert.Equal(PatchedVtableHook, Read<int>(hook, "HookId"));
            Assert.Equal(SlotOnlyHook, Read<int?>(hook, "OtherHookId"));
            Assert.Equal(HookableStatuses.OnlyOnce, Read<int>(hook, "HookableStatusId"));
            Assert.Equal("mario", Read<string>(hook, "Kind"));
            Assert.Equal("OnFrame5", Read<string>(hook, "SlotName"));
            Assert.False(Read<bool>(hook, "SlotHookClash"));
        }

        [Theory]
        [InlineData(OtherSlotHook)]
        [InlineData(OtherKindHook)]
        [InlineData(OffsetOnlyHook)]
        public async Task RowsOnAnotherSlotOrKind_DoNotMatch(int otherHookId)
        {
            AddMoveset(1, SlotOnlyHook, HookMethods.SmashlineKind);
            AddMoveset(2, otherHookId, otherHookId == OffsetOnlyHook ? HookMethods.OffsetPatch : HookMethods.SmashlineKind);

            var pair = await PredictPair();

            Assert.Equal("compatible", Severity(pair));
            Assert.Empty(Read<List<int>>(pair, "ConflictingHookIds"));
        }

        [Fact]
        public async Task TheSameRow_TwoWholeKindReplacements_FollowTheHookableStatus()
        {
            AddMoveset(1, PatchedVtableHook, HookMethods.SmashlineKind);
            AddMoveset(2, PatchedVtableHook, HookMethods.OffsetPatch);

            var pair = await PredictPair();

            Assert.Equal("warning", Severity(pair));
            Assert.False(Read<bool>(OnlyHook(pair), "SlotHookClash"));
        }

        [Fact]
        public async Task TwoPerCostumeReplacements_NeverConflict_EvenOnAOnceOnlyHook()
        {
            AddMoveset(1, SlotOnlyHook, HookMethods.SmashlineCostume);
            AddMoveset(2, SlotOnlyHook, HookMethods.SmashlineCostume);

            var pair = await PredictPair();

            Assert.Equal("compatible", Severity(pair));
            Assert.Empty(Read<List<int>>(pair, "ConflictingHookIds"));
        }

        [Theory]
        [InlineData(HookMethods.SmashlineKind)]
        [InlineData(HookMethods.OffsetPatch)]
        public async Task PerCostumeAgainstWholeKindOrPatched_IsFlaggedAsAClash(int otherMethod)
        {
            AddMoveset(1, PatchedVtableHook, HookMethods.SmashlineCostume);
            AddMoveset(2, PatchedVtableHook, otherMethod);

            var pair = await PredictPair();

            // The hook itself tolerates many users, so the clash alone makes the pair incompatible.
            Assert.Equal("incompatible", Severity(pair));
            Assert.True(Read<bool>(OnlyHook(pair), "SlotHookClash"));
        }

        private MovesetController CreateMovesetController()
        {
            var userManager = MockUserManagerFactory.Create("modder-1", _db.Context.Users);
            var controller = new MovesetController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private static CreateMovesetDto MovesetDto(int hookId, int method) => new()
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
            DependencyIds = new List<int>(),
            Hooks = new List<MovesetHookDto> { new() { HookId = hookId, Method = method } },
            Articles = new List<MovesetArticleDto>(),
            Modders = new List<MovesetModderDto> { new() { ModderId = 5, RoleIds = new List<int> { ContributionRoles.Coding } } }
        };

        [Theory]
        [InlineData(SlotOnlyHook, HookMethods.OffsetPatch)]
        [InlineData(OffsetOnlyHook, HookMethods.SmashlineKind)]
        [InlineData(OffsetOnlyHook, HookMethods.SmashlineCostume)]
        [InlineData(PatchedVtableHook, 3)]
        public async Task PostMoveset_AMethodTheHookDoesNotSupport_IsRejected(int hookId, int method)
        {
            var result = await CreateMovesetController().PostMoveset(MovesetDto(hookId, method));

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Empty(_db.Context.Movesets);
        }

        [Theory]
        [InlineData(SlotOnlyHook, HookMethods.SmashlineCostume)]
        [InlineData(PatchedVtableHook, HookMethods.OffsetPatch)]
        [InlineData(PatchedVtableHook, HookMethods.SmashlineKind)]
        public async Task PostMoveset_ASupportedMethod_IsStored(int hookId, int method)
        {
            var result = await CreateMovesetController().PostMoveset(MovesetDto(hookId, method));

            Assert.IsType<CreatedAtActionResult>(result.Result);
            Assert.Equal(method, _db.Context.MovesetHooks.Single().Method);
        }
    }
}
