using Amazon.S3;
using Amazon.S3.Model;
using CustomCharInfo.server.Controllers;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Tests.TestHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    // A moveset's gallery: saving, the edit diff, the after-create attach, and the upload type.
    public class MovesetGalleryTests : IDisposable
    {
        private static readonly byte[] OnePixelPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

        private readonly TestDbContextFactory _db = new();
        private readonly Mock<IAmazonS3> _s3 = new();

        private const int ModderId = 5;

        public MovesetGalleryTests()
        {
            SeedData.SeedLookups(_db.Context);
            _db.Context.Series.Add(new Series { SeriesId = 1, SeriesName = "Test Series" });
            _db.Context.SaveChanges();
            SeedData.AddUser(_db.Context, "modder-1", UserTypes.Modder, ModderId);
            SeedData.AddModder(_db.Context, ModderId, "modder-1", "Modder");
        }

        public void Dispose() => _db.Dispose();

        private MovesetController CreateController(string? currentUserId = "modder-1")
        {
            var userManager = MockUserManagerFactory.Create(currentUserId, _db.Context.Users);
            var controller = new MovesetController(_db.Context, userManager.Object);
            controller.SetFakeUser();
            return controller;
        }

        private UploadController CreateUploadController()
        {
            var userManager = MockUserManagerFactory.Create("modder-1", _db.Context.Users);
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["R2:BucketName"] = "bucket",
                    ["R2:PublicBaseUrl"] = "https://img.example",
                })
                .Build();
            var controller = new UploadController(_db.Context, userManager.Object, _s3.Object, config);
            controller.SetFakeUser();
            return controller;
        }

        private static CreateMovesetDto Dto(params MovesetMediaDto[] gallery) => new()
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
            Modders = new List<MovesetModderDto> { new() { ModderId = ModderId, RoleIds = new List<int> { ContributionRoles.Coding } } },
            Gallery = gallery.ToList()
        };

        private static MovesetMediaDto Image(string url, string? description = null) =>
            new() { Kind = MediaKinds.Image, Url = url, Description = description };

        private static MovesetMediaDto Video(string url) => new() { Kind = MediaKinds.Video, Url = url };

        private async Task<int> CreateAsync(CreateMovesetDto dto)
        {
            var created = Assert.IsType<CreatedAtActionResult>((await CreateController().PostMoveset(dto)).Result);
            return Assert.IsType<Moveset>(created.Value).MovesetId;
        }

        private List<MovesetMedia> Stored(int movesetId) => _db.Context.MovesetMedia
            .AsNoTracking()
            .Where(m => m.MovesetId == movesetId)
            .OrderBy(m => m.SortOrder)
            .ToList();

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=42s")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abc")]
        [InlineData("https://youtube.com/shorts/dQw4w9WgXcQ")]
        [InlineData("http://m.youtube.com/watch?v=dQw4w9WgXcQ")]
        public void CanonicalYouTubeUrl_AcceptsEveryYouTubeForm(string url)
        {
            Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", MovesetGallery.CanonicalYouTubeUrl(url));
        }

        [Theory]
        [InlineData("https://vimeo.com/123456")]
        [InlineData("https://www.youtube.com/watch?v=short")]
        [InlineData("https://www.youtube.com/channel/abc")]
        [InlineData("https://notyoutube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("not a link")]
        [InlineData(null)]
        public void CanonicalYouTubeUrl_RejectsEverythingElse(string? url)
        {
            Assert.Null(MovesetGallery.CanonicalYouTubeUrl(url));
        }

        [Fact]
        public async Task Create_StoresTheGalleryInOrder_WithVideosCanonical()
        {
            var id = await CreateAsync(Dto(Image("https://img.example/a.png", " Side B "), Video("https://youtu.be/dQw4w9WgXcQ")));

            var stored = Stored(id);
            Assert.Equal(new[] { "https://img.example/a.png", "https://www.youtube.com/watch?v=dQw4w9WgXcQ" }, stored.Select(m => m.Url));
            Assert.Equal("Side B", stored[0].Description);
            Assert.Equal(MediaKinds.Video, stored[1].Kind);
        }

        [Fact]
        public async Task Create_RejectsBadItems()
        {
            async Task AssertBad(params MovesetMediaDto[] gallery) =>
                Assert.IsType<BadRequestObjectResult>((await CreateController().PostMoveset(Dto(gallery))).Result);

            await AssertBad(Image("http://img.example/a.png"));
            await AssertBad(Image("/uploads/a.png"));
            await AssertBad(Video("https://vimeo.com/1"));
            await AssertBad(new MovesetMediaDto { Kind = 9, Url = "https://img.example/a.png" });
            await AssertBad(Image("https://img.example/a.png"), Image("https://img.example/a.png"));
            await AssertBad(Image("https://img.example/a.png", new string('x', 201)));
            await AssertBad(Enumerable.Range(0, 51).Select(i => Image($"https://img.example/{i}.png")).ToArray());
            Assert.Empty(_db.Context.Movesets);
        }

        [Fact]
        public async Task Update_KeepsAnItemsIdAndPick_AndRecordsTheChange()
        {
            var id = await CreateAsync(Dto(Image("https://img.example/a.png"), Image("https://img.example/b.png")));
            var kept = _db.Context.MovesetMedia.Single(m => m.Url == "https://img.example/b.png");
            kept.IsPick = true;
            _db.Context.SaveChanges();

            // b moves first with a description, a goes, c arrives.
            var result = await CreateController().PutMoveset(id, Dto(Image("https://img.example/b.png", "Now first"), Image("https://img.example/c.png"), Image("https://img.example/d.png")));

            Assert.IsType<NoContentResult>(result);
            var stored = Stored(id);
            Assert.Equal(new[] { "https://img.example/b.png", "https://img.example/c.png", "https://img.example/d.png" }, stored.Select(m => m.Url));
            Assert.Equal(kept.MovesetMediaId, stored[0].MovesetMediaId);
            Assert.True(stored[0].IsPick);
            Assert.Equal("Now first", stored[0].Description);
            var log = _db.Context.ActionLogs.OrderByDescending(l => l.ActionLogId).First();
            Assert.Contains("Gallery", log.Diff);
            Assert.Contains("3 items", log.Diff);
            Assert.Contains("2 items", log.Diff);
        }

        [Fact]
        public async Task Update_SameCountDifferentContent_IsStillInTheDiff()
        {
            var id = await CreateAsync(Dto(Image("https://img.example/a.png")));

            await CreateController().PutMoveset(id, Dto(Image("https://img.example/a.png", "Described")));

            var log = _db.Context.ActionLogs.OrderByDescending(l => l.ActionLogId).First();
            Assert.Contains("1 item (edited)", log.Diff);
        }

        [Fact]
        public async Task Update_WithoutAGallery_KeepsIt()
        {
            var id = await CreateAsync(Dto(Image("https://img.example/a.png")));
            var dto = Dto();
            dto.Gallery = null;

            Assert.IsType<NoContentResult>(await CreateController().PutMoveset(id, dto));

            Assert.Single(Stored(id));
        }

        [Fact]
        public async Task PatchImages_AddsGalleryItems_ButCannotDropAny()
        {
            var id = await CreateAsync(Dto(Video("https://youtu.be/dQw4w9WgXcQ")));

            var added = await CreateController().PatchMovesetImages(id, new MovesetImagesDto
            {
                Gallery = new() { Image("https://img.example/first.png"), Video("https://youtu.be/dQw4w9WgXcQ") }
            });
            var dropped = await CreateController().PatchMovesetImages(id, new MovesetImagesDto
            {
                Gallery = new() { Image("https://img.example/first.png") }
            });

            Assert.IsType<NoContentResult>(added);
            Assert.IsType<ConflictObjectResult>(dropped);
            Assert.Equal(new[] { MediaKinds.Image, MediaKinds.Video }, Stored(id).Select(m => m.Kind));
        }

        [Fact]
        public async Task GetMoveset_ReturnsTheGallery()
        {
            var id = await CreateAsync(Dto(Image("https://img.example/a.png", "Side B")));

            var result = await CreateController().GetMoveset(id.ToString());

            var detail = Assert.IsType<MovesetDetailDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
            var item = Assert.Single(detail.MovesetMedia);
            Assert.Equal("Side B", item.Description);
            Assert.NotNull(item.MovesetMediaId);
        }

        private static IFormFile PngFile(long? reportedLength = null) =>
            new FormFile(new MemoryStream(OnePixelPng), 0, reportedLength ?? OnePixelPng.Length, "File", "shot.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png",
            };

        [Fact]
        public async Task Upload_GalleryType_TakesAnyShape_UnderItsOwnFolder()
        {
            var result = await CreateUploadController().UploadMovesetImage(new ImageUploadDto { File = PngFile(), Type = "gallery", ItemName = "Waluigi" });

            Assert.IsType<OkObjectResult>(result);
            _s3.Verify(s => s.PutObjectAsync(
                It.Is<PutObjectRequest>(r => r.Key.StartsWith("uploads/moveset-gallery/gallery_")),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Upload_GalleryType_RejectsFilesOverTheCap()
        {
            var result = await CreateUploadController().UploadMovesetImage(new ImageUploadDto { File = PngFile(MovesetGallery.MaxUploadBytes + 1), Type = "gallery", ItemName = "Waluigi" });

            Assert.IsType<BadRequestObjectResult>(result);
            _s3.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Upload_FixedSizeTypes_StillCheckDimensions()
        {
            var result = await CreateUploadController().UploadMovesetImage(new ImageUploadDto { File = PngFile(), Type = "thumb_h", ItemName = "Waluigi" });

            Assert.IsType<BadRequestObjectResult>(result);
        }
    }
}
