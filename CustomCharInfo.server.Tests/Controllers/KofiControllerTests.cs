using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class KofiControllerTests : IDisposable
    {
        private const string Token = "test-token";

        private readonly TestDbContextFactory _db = new();

        public KofiControllerTests()
        {
            SeedData.SeedLookups(_db.Context);
            SeedData.AddUser(_db.Context, "admin-1", UserTypes.Admin);
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder);
        }

        public void Dispose() => _db.Dispose();

        private KofiController CreateController(string? currentUserId = null, string? configuredToken = Token)
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Kofi:VerificationToken"] = configuredToken })
                .Build();
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new KofiController(_db.Context, userManager.Object, config);
            controller.SetFakeUser();
            return controller;
        }

        private static string Payload(string messageId = "msg-1", string token = Token, string amount = "3.00", string currency = "USD") =>
            JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["verification_token"] = token,
                ["message_id"] = messageId,
                ["timestamp"] = "2026-12-04T23:30:00Z",
                ["type"] = "Donation",
                ["is_public"] = true,
                ["from_name"] = "Jo Example",
                ["message"] = "Good luck",
                ["amount"] = amount,
                ["email"] = "jo@example.com",
                ["currency"] = currency,
                ["is_subscription_payment"] = false,
                ["kofi_transaction_id"] = "txn-1",
                ["shipping"] = new { street_address = "1 Example Street" },
            });

        private async Task<KofiPayment> Receive(string messageId = "msg-1", string amount = "3.00", string currency = "USD")
        {
            Assert.IsType<OkResult>(await CreateController().Webhook(Payload(messageId, amount: amount, currency: currency)));
            return _db.Context.KofiPayments.AsNoTracking().Single(p => p.MessageId == messageId);
        }

        [Fact]
        public async Task Webhook_StoresAPendingPayment_WithoutEmailOrShipping()
        {
            var payment = await Receive();

            Assert.Equal(KofiStatuses.Pending, payment.Status);
            Assert.Equal(3m, payment.Amount);
            Assert.Equal("Donation", payment.Type);
            Assert.Equal("Jo Example", payment.FromName);
            Assert.Equal(new DateTime(2026, 12, 4, 23, 30, 0, DateTimeKind.Utc), DateTime.SpecifyKind(payment.Timestamp, DateTimeKind.Utc));
            var stored = JsonSerializer.Serialize(payment);
            Assert.DoesNotContain("jo@example.com", stored);
            Assert.DoesNotContain("Example Street", stored);
            Assert.Empty(_db.Context.FundingEntries);
        }

        [Fact]
        public async Task Webhook_RefusesAWrongToken_AndAnUnsetKey()
        {
            Assert.IsType<UnauthorizedResult>(await CreateController().Webhook(Payload(token: "wrong")));
            Assert.IsType<UnauthorizedResult>(await CreateController(configuredToken: null).Webhook(Payload()));
            Assert.IsType<UnauthorizedResult>(await CreateController(configuredToken: "").Webhook(Payload(token: "")));
            Assert.Empty(_db.Context.KofiPayments);
        }

        [Fact]
        public async Task Webhook_RefusesABodyThatIsNotAPayment()
        {
            Assert.IsType<BadRequestResult>(await CreateController().Webhook(null));
            Assert.IsType<BadRequestResult>(await CreateController().Webhook("not json"));
        }

        [Fact]
        public async Task Webhook_ARepeatedMessage_IsStoredOnce()
        {
            await Receive();

            Assert.IsType<OkResult>(await CreateController().Webhook(Payload()));

            Assert.Single(_db.Context.KofiPayments);
        }

        [Fact]
        public async Task AdminRoutes_RefuseNonAdmins()
        {
            var payment = await Receive();
            var modder = CreateController("modder-1");

            Assert.IsType<ForbidResult>(await modder.GetPayments());
            Assert.IsType<ForbidResult>(await modder.CountPayment(payment.KofiPaymentId, new KofiCountDto()));
            Assert.IsType<ForbidResult>(await modder.DismissPayment(payment.KofiPaymentId));
            Assert.IsType<ForbidResult>(await modder.ReopenPayment(payment.KofiPaymentId));
        }

        [Fact]
        public async Task Count_CreatesAKofiEntry_DatedFromThePayment()
        {
            var payment = await Receive();
            var admin = CreateController("admin-1");

            Assert.IsType<OkObjectResult>(await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto { Note = "December" }));

            var entry = _db.Context.FundingEntries.AsNoTracking().Single();
            Assert.Equal(3m, entry.AmountUsd);
            Assert.Equal(new DateOnly(2026, 12, 4), entry.ReceivedOn);
            Assert.Equal(FundingSources.Kofi, entry.Source);
            Assert.Equal(payment.KofiPaymentId, entry.KofiPaymentId);
            Assert.Equal("December", entry.Note);
            Assert.Equal(KofiStatuses.Counted, _db.Context.KofiPayments.AsNoTracking().Single().Status);
            Assert.IsType<ConflictObjectResult>(await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto()));
            Assert.Single(_db.Context.FundingEntries);
        }

        [Fact]
        public async Task Count_NeedsAUsdAmount_WhenThePaymentIsInAnotherCurrency()
        {
            var payment = await Receive(amount: "5.00", currency: "EUR");
            var admin = CreateController("admin-1");

            Assert.IsType<BadRequestObjectResult>(await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto()));
            Assert.Empty(_db.Context.FundingEntries);

            Assert.IsType<OkObjectResult>(await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto { AmountUsd = 5.4m }));
            Assert.Equal(5.4m, _db.Context.FundingEntries.AsNoTracking().Single().AmountUsd);
        }

        [Fact]
        public async Task Dismiss_ThenReopen_ReturnsToPending()
        {
            var payment = await Receive();
            var admin = CreateController("admin-1");

            Assert.IsType<OkObjectResult>(await admin.DismissPayment(payment.KofiPaymentId));
            Assert.Equal(KofiStatuses.Dismissed, _db.Context.KofiPayments.AsNoTracking().Single().Status);
            Assert.IsType<ConflictObjectResult>(await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto()));

            Assert.IsType<OkObjectResult>(await admin.ReopenPayment(payment.KofiPaymentId));
            Assert.Equal(KofiStatuses.Pending, _db.Context.KofiPayments.AsNoTracking().Single().Status);
        }

        [Fact]
        public async Task Reopen_RemovesTheEntryACountCreated()
        {
            var payment = await Receive();
            var admin = CreateController("admin-1");
            await admin.CountPayment(payment.KofiPaymentId, new KofiCountDto());

            Assert.IsType<OkObjectResult>(await admin.ReopenPayment(payment.KofiPaymentId));

            Assert.Empty(_db.Context.FundingEntries);
            Assert.Equal(KofiStatuses.Pending, _db.Context.KofiPayments.AsNoTracking().Single().Status);
        }

        [Fact]
        public async Task GetPayments_FiltersByStatus()
        {
            var first = await Receive("msg-1");
            await Receive("msg-2");
            var admin = CreateController("admin-1");
            await admin.DismissPayment(first.KofiPaymentId);

            var pending = Assert.IsType<List<KofiPayment>>(Assert.IsType<OkObjectResult>(await admin.GetPayments(KofiStatuses.Pending)).Value);
            var all = Assert.IsType<List<KofiPayment>>(Assert.IsType<OkObjectResult>(await admin.GetPayments()).Value);

            Assert.Equal("msg-2", Assert.Single(pending).MessageId);
            Assert.Equal(2, all.Count);
        }

        [Fact]
        public async Task DeletingACountedEntry_ReturnsThePaymentToTheInbox()
        {
            var payment = await Receive();
            await CreateController("admin-1").CountPayment(payment.KofiPaymentId, new KofiCountDto());
            var entryId = _db.Context.FundingEntries.AsNoTracking().Single().FundingEntryId;
            var userManager = MockUserManagerFactory.Create("admin-1", _db.Context.Users);
            var funding = new FundingController(_db.Context, userManager.Object);
            funding.SetFakeUser();

            Assert.IsType<NoContentResult>(await funding.DeleteEntry(entryId));

            Assert.Equal(KofiStatuses.Pending, _db.Context.KofiPayments.AsNoTracking().Single().Status);
        }
    }
}
