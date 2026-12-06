using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomCharInfo.server.Tests
{
    public class ModelSnapshotTests
    {
        [Fact]
        public void Snapshot_MatchesTheModel()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql("Host=localhost;Database=unused")
                .Options;
            using var context = new AppDbContext(options);

            Assert.False(
                context.Database.HasPendingModelChanges(),
                "The model differs from AppDbContextModelSnapshot. A migration or its snapshot entry is missing or misplaced.");
        }
    }
}
