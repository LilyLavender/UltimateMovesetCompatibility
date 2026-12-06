using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models.DTOs;

using SixLabors.ImageSharp;
using Microsoft.AspNetCore.Authorization;
using Amazon.S3;
using Amazon.S3.Model;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/upload")]
    public class UploadController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        private readonly IAmazonS3 _s3;

        private readonly IConfiguration _config;

        private const string GalleryType = "gallery";
        private const string DependencyLogoType = "dependency_logo";
        private const long MaxLogoBytes = 1024 * 1024;

        // Server-trusted extension -> content-type map. Never trust the client-supplied
        // IFormFile.ContentType or filename extension for what actually gets served back.
        private static readonly Dictionary<string, string> AllowedImageContentTypes = new()
        {
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" },
            { ".webp", "image/webp" },
        };

        public UploadController(AppDbContext context, UserManager<ApplicationUser> userManager, IAmazonS3 s3, IConfiguration config)
        {
            _context = context;
            _userManager = userManager;
            _s3 = s3;
            _config = config;
        }

        private async Task<string> UploadToR2Async(IFormFile file, string key, string contentType)
        {
            var bucket = _config["R2:BucketName"];
            using var stream = file.OpenReadStream();
            await _s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                DisablePayloadSigning = true, // R2 doesn't support the SDK's default chunked/streaming SigV4 payload signing.
            });

            var publicBaseUrl = _config["R2:PublicBaseUrl"]?.TrimEnd('/');
            return $"{publicBaseUrl}/{key}";
        }

        [HttpPost("moveset-image")]
        [Authorize]
        public async Task<IActionResult> UploadMovesetImage([FromForm] ImageUploadDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsModder())
                return Forbid();

            if (dto.File == null || string.IsNullOrWhiteSpace(dto.Type))
                return BadRequest("Missing file or type");

            var allowedTypes = new Dictionary<string, (int width, int height)?>
            {
                { "thumb_h", (340, 82) },
                { "moveset_hero", (1200, 1200) },
                { "series_icon", (800, 800) },
                { GalleryType, null },
                { DependencyLogoType, null },
            };

            if (!allowedTypes.TryGetValue(dto.Type, out var expectedSize))
                return BadRequest("Invalid type. Must be one of " + string.Join(", ", allowedTypes.Keys));

            if (dto.Type == GalleryType && dto.File.Length > MovesetGallery.MaxUploadBytes)
                return BadRequest($"Gallery images can be at most {MovesetGallery.MaxUploadBytes / (1024 * 1024)} MB.");

            if (dto.Type == DependencyLogoType)
            {
                if (!user.IsAdmin())
                    return Forbid();
                if (dto.File.Length > MaxLogoBytes)
                    return BadRequest("Dependency logos can be at most 1 MB.");
            }

            var ext = Path.GetExtension(dto.File.FileName).ToLowerInvariant();
            if (!AllowedImageContentTypes.TryGetValue(ext, out var contentType))
                return BadRequest("Invalid file type. Must be one of: " + string.Join(", ", AllowedImageContentTypes.Keys));

            try
            {
                using var imageStream = dto.File.OpenReadStream();
                var info = Image.Identify(imageStream);
                if (expectedSize is { } size && (info.Width != size.width || info.Height != size.height))
                    return BadRequest($"Invalid image dimensions. {dto.Type} must be {size.width}x{size.height}");
            }
            catch (ImageFormatException)
            {
                return BadRequest("File is not a valid image.");
            }

            // Create GUID filename
            var guid = Guid.NewGuid();
            var fileName = $"{dto.Type}_{guid}{ext}";

            var keyPrefix = dto.Type switch
            {
                "series_icon" => "series-icons",
                GalleryType => "moveset-gallery",
                DependencyLogoType => "dependency-logos",
                _ => "moveset-ui",
            };
            var key = $"uploads/{keyPrefix}/{fileName}";

            var url = await UploadToR2Async(dto.File, key, contentType);

            return Ok(new { url });
        }

        [HttpPost("blog-image")]
        [Authorize]
        public async Task<IActionResult> UploadBlogImage([FromForm] BlogImageUploadDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsModder())
                return Forbid();

            if (dto.File == null || dto.File.Length == 0)
                return BadRequest("File is missing.");

            var fileExt = Path.GetExtension(dto.File.FileName).ToLowerInvariant();
            if (!AllowedImageContentTypes.TryGetValue(fileExt, out var contentType))
                return BadRequest("Invalid file type. Must be one of: " + string.Join(", ", AllowedImageContentTypes.Keys));

            try
            {
                using var imageStream = dto.File.OpenReadStream();
                using var image = Image.Load(imageStream);
            }
            catch (UnknownImageFormatException)
            {
                return BadRequest("File is not a valid image.");
            }

            var fileName = $"{Guid.NewGuid()}{fileExt}";
            var key = $"uploads/blog-images/{fileName}";

            var url = await UploadToR2Async(dto.File, key, contentType);

            return Ok(new { url });
        }
    }
}
