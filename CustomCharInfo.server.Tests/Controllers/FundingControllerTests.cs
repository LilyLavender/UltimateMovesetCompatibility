using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class FundingControllerTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();

        public FundingControllerTests()
        {
            SeedData.SeedLookups(_db.Context);
            SeedData.AddUser(_db.Context, "admin-1", UserTypes.Admin);
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder);
        }

        public void Dispose() => _db.Dispose();

        private FundingController CreateController(string? currentUserId = null)
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new FundingController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private static JsonElement Json(IActionResult result) =>
            JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);

        private static DateOnly ThisMonth()
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return new DateOnly(today.Year, today.Month, 1);
        }

        [Fact]
        public async Task GetFunding_IsDisabledUntilAStartMonthAndACostExist()
        {
            Assert.False(Json(await CreateController().GetFunding()).GetProperty("Enabled").GetBoolean());

            var admin = CreateController("admin-1");
            await admin.PutSettings(new FundingSettingsDto { StartMonth = ThisMonth(), KofiUrl = "https://ko-fi.com/example" });
            Assert.False(Json(await CreateController().GetFunding()).GetProperty("Enabled").GetBoolean());

            await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 30m });
            Assert.True(Json(await CreateController().GetFunding()).GetProperty("Enabled").GetBoolean());
        }

        [Fact]
        public async Task GetFunding_GivesTotalsOnly()
        {
            var admin = CreateController("admin-1");
            await admin.PutSettings(new FundingSettingsDto { StartMonth = ThisMonth().AddDays(9), KofiUrl = "https://ko-fi.com/example" });
            await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 30m });
            await admin.PostEntry(new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 12.5m, Note = "from a named donor" });
            await admin.PostEntry(new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 5.5m });

            var result = await CreateController().GetFunding();
            var json = Json(result);

            Assert.Equal(18m, json.GetProperty("Target").GetProperty("Covered").GetDecimal());
            Assert.Equal(30m, json.GetProperty("Target").GetProperty("Cost").GetDecimal());
            Assert.Equal("https://ko-fi.com/example", json.GetProperty("KofiUrl").GetString());
            Assert.Equal(1, json.GetProperty("Months").GetArrayLength());
            Assert.DoesNotContain("named donor", json.GetRawText());
            Assert.Equal(ThisMonth(), _db.Context.FundingSettings.AsNoTracking().Single().StartMonth);
        }

        [Fact]
        public async Task AdminRoutes_RefuseNonAdmins()
        {
            var modder = CreateController("modder-1");

            Assert.IsType<ForbidResult>(await modder.GetSettings());
            Assert.IsType<ForbidResult>(await modder.PutSettings(new FundingSettingsDto()));
            Assert.IsType<ForbidResult>(await modder.GetCosts());
            Assert.IsType<ForbidResult>(await modder.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 30m }));
            Assert.IsType<ForbidResult>(await modder.DeleteCost(1));
            Assert.IsType<ForbidResult>(await modder.GetEntries());
            Assert.IsType<ForbidResult>(await modder.PostEntry(new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 5m }));
            Assert.IsType<ForbidResult>(await modder.PutEntry(1, new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 5m }));
            Assert.IsType<ForbidResult>(await modder.DeleteEntry(1));
        }

        [Fact]
        public async Task PostCost_ReplacesTheCostOfTheSameMonth_AndRefusesBadAmounts()
        {
            var admin = CreateController("admin-1");

            await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 30m });
            await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth().AddDays(3), AmountUsd = 35m });

            Assert.Equal(35m, _db.Context.FundingMonthlyCosts.AsNoTracking().Single().AmountUsd);
            Assert.IsType<BadRequestObjectResult>(await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 0m }));
            Assert.IsType<BadRequestObjectResult>(await admin.PostCost(new FundingCostDto { EffectiveMonth = ThisMonth(), AmountUsd = 1.005m }));
        }

        [Fact]
        public async Task Entries_CanBeAddedEditedAndDeleted()
        {
            var admin = CreateController("admin-1");

            await admin.PostEntry(new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 5m, Note = "  first  " });
            var entry = _db.Context.FundingEntries.AsNoTracking().Single();
            Assert.Equal("first", entry.Note);
            Assert.Equal(FundingSources.Manual, entry.Source);
            Assert.Equal("admin-1", entry.CreatedByUserId);

            Assert.IsType<OkObjectResult>(await admin.PutEntry(entry.FundingEntryId, new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 7m }));
            Assert.Equal(7m, _db.Context.FundingEntries.AsNoTracking().Single().AmountUsd);
            Assert.IsType<BadRequestObjectResult>(await admin.PutEntry(entry.FundingEntryId, new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = -1m }));
            Assert.IsType<NotFoundResult>(await admin.PutEntry(999, new FundingEntryDto { ReceivedOn = ThisMonth(), AmountUsd = 7m }));

            Assert.IsType<NoContentResult>(await admin.DeleteEntry(entry.FundingEntryId));
            Assert.Empty(_db.Context.FundingEntries.AsNoTracking());
        }

        [Fact]
        public async Task PutSupporter_TogglesTheBadge_ForAdminsOnly()
        {
            SeedData.AddModder(_db.Context, 7, "modder-1", "Modder");
            var admin = CreateController("admin-1");

            Assert.IsType<ForbidResult>(await CreateController("modder-1").PutSupporter(7, new SupporterDto { IsSupporter = true }));
            Assert.IsType<NotFoundResult>(await admin.PutSupporter(999, new SupporterDto { IsSupporter = true }));

            Assert.IsType<NoContentResult>(await admin.PutSupporter(7, new SupporterDto { IsSupporter = true }));
            Assert.True(_db.Context.Modders.AsNoTracking().Single(m => m.ModderId == 7).IsSupporter);

            Assert.IsType<NoContentResult>(await admin.PutSupporter(7, new SupporterDto { IsSupporter = false }));
            Assert.False(_db.Context.Modders.AsNoTracking().Single(m => m.ModderId == 7).IsSupporter);
        }

        [Fact]
        public async Task PutSettings_RefusesALinkThatIsNotHttps()
        {
            var result = await CreateController("admin-1").PutSettings(new FundingSettingsDto { KofiUrl = "http://ko-fi.com/example" });

            Assert.IsType<BadRequestObjectResult>(result);
        }
    }
}
