using System.Net;
using System.Text;
using System.Text.Json;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Services;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests.Services
{
    public class GameBananaUpdateServiceTests : IDisposable
    {
        private readonly TestDbContextFactory _db = new();
        private int _calls;

        public GameBananaUpdateServiceTests()
        {
            SeedData.SeedLookups(_db.Context);
        }

        public void Dispose() => _db.Dispose();

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
            public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(_respond(request));
        }

        private GameBananaUpdateService CreateService(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            var handler = new StubHandler(_ =>
            {
                _calls++;
                return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            });
            return new GameBananaUpdateService(new HttpClient(handler), _db.Context);
        }

        private void AddMoveset(int releaseStateId = ReleaseStates.Released, string? modPageUrl = "https://gamebanana.com/mods/123", DateTime? updatedAt = null, DateTime? checkedAt = null)
        {
            _db.Context.Movesets.Add(new Moveset
            {
                MovesetId = 1,
                ModdedCharName = "One",
                VanillaCharInternalName = "mario",
                SlottedId = "one",
                ReleaseStateId = releaseStateId,
                ModPageUrl = modPageUrl,
                GameBananaUpdatedAt = updatedAt,
                GameBananaCheckedAt = checkedAt
            });
            _db.Context.SaveChanges();
        }

        private Moveset Saved() => _db.Context.Movesets.AsNoTracking().Single();

        private static DateTime At(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;

        private static DateTime? Parse(string json)
        {
            using var document = JsonDocument.Parse(json);
            return GameBananaUpdateService.LastUpdateFromMod(document.RootElement);
        }

        [Theory]
        [InlineData("https://gamebanana.com/mods/123", 123L)]
        [InlineData("http://www.gamebanana.com/mods/45/", 45L)]
        [InlineData(" https://GameBanana.com/mods/7?x=1 ", 7L)]
        [InlineData("https://gamebanana.com/wips/123", null)]
        [InlineData("https://gamebanana.com/mods/123abc", null)]
        [InlineData("https://github.com/a/b", null)]
        [InlineData(null, null)]
        public void ModIdFromUrl_ReadsOnlyModPages(string? url, long? expected)
        {
            Assert.Equal(expected, GameBananaUpdateService.ModIdFromUrl(url));
        }

        [Fact]
        public void LastUpdateFromMod_IsTheNewestFileThatIsNotArchived()
        {
            var json = """
                {"_tsDateAdded":100,"_tsDateUpdated":900,
                 "_aFiles":[{"_tsDateAdded":300},{"_tsDateAdded":500,"_bIsArchived":true},{"_tsDateAdded":200,"_bIsArchived":false}]}
                """;
            Assert.Equal(At(300), Parse(json));
        }

        [Fact]
        public void LastUpdateFromMod_FallsBackToTheModDates()
        {
            Assert.Equal(At(900), Parse("""{"_tsDateAdded":100,"_tsDateUpdated":900,"_aFiles":[{"_tsDateAdded":500,"_bIsArchived":true}]}"""));
            Assert.Equal(At(100), Parse("""{"_tsDateAdded":100}"""));
            Assert.Null(Parse("{}"));
        }

        [Fact]
        public async Task RefreshIfDue_StoresTheDateAndStampsTheCheck()
        {
            AddMoveset();
            await CreateService("""{"_aFiles":[{"_tsDateAdded":1700000000}]}""").RefreshIfDueAsync(1);

            Assert.Equal(1, _calls);
            Assert.Equal(At(1700000000), Saved().GameBananaUpdatedAt);
            Assert.NotNull(Saved().GameBananaCheckedAt);
        }

        [Fact]
        public async Task RefreshIfDue_AsksOnlyOncePerInterval()
        {
            AddMoveset(checkedAt: DateTime.UtcNow.AddHours(-1));
            await CreateService("""{"_aFiles":[{"_tsDateAdded":1700000000}]}""").RefreshIfDueAsync(1);

            Assert.Equal(0, _calls);
            Assert.Null(Saved().GameBananaUpdatedAt);
        }

        [Fact]
        public async Task RefreshIfDue_AsksAgainAfterTheInterval()
        {
            AddMoveset(checkedAt: DateTime.UtcNow.AddHours(-25));
            await CreateService("""{"_aFiles":[{"_tsDateAdded":1700000000}]}""").RefreshIfDueAsync(1);

            Assert.Equal(1, _calls);
            Assert.Equal(At(1700000000), Saved().GameBananaUpdatedAt);
        }

        [Fact]
        public async Task RefreshIfDue_KeepsANewerStoredDate()
        {
            AddMoveset(updatedAt: At(1800000000));
            await CreateService("""{"_aFiles":[{"_tsDateAdded":1700000000}]}""").RefreshIfDueAsync(1);

            Assert.Equal(1, _calls);
            Assert.Equal(At(1800000000), Saved().GameBananaUpdatedAt);
        }

        [Theory]
        [InlineData(ReleaseStates.OpenBeta, "https://gamebanana.com/mods/123")]
        [InlineData(ReleaseStates.Released, "https://github.com/a/b")]
        [InlineData(ReleaseStates.Released, null)]
        public async Task RefreshIfDue_SkipsMovesetsWithNoReleasedGameBananaMod(int releaseStateId, string? modPageUrl)
        {
            AddMoveset(releaseStateId, modPageUrl);
            await CreateService("""{"_aFiles":[{"_tsDateAdded":1700000000}]}""").RefreshIfDueAsync(1);

            Assert.Equal(0, _calls);
            Assert.Null(Saved().GameBananaCheckedAt);
        }

        [Fact]
        public async Task RefreshIfDue_LeavesTheDateAloneWhenTheCallFails()
        {
            AddMoveset(updatedAt: At(1600000000));
            await CreateService("nope", HttpStatusCode.TooManyRequests).RefreshIfDueAsync(1);
            Assert.Equal(At(1600000000), Saved().GameBananaUpdatedAt);

            // A body that is not JSON is swallowed too.
            _db.Context.Movesets.ExecuteUpdate(s => s.SetProperty(m => m.GameBananaCheckedAt, (DateTime?)null));
            await CreateService("<html>").RefreshIfDueAsync(1);
            Assert.Equal(2, _calls);
            Assert.Equal(At(1600000000), Saved().GameBananaUpdatedAt);
        }
    }
}
