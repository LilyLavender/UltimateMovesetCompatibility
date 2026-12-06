using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;

namespace CustomCharInfo.server.Controllers
{
    // Management of dependencies.
    [ApiController]
    [Route("api/admin/dependencies")]
    public class DependencyController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public DependencyController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private async Task<bool> IsAdminAsync()
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            return user.IsAdmin();
        }

        private static string? Validate(SaveDependencyDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "A dependency needs a name.";
            if (dto.Name.Trim().Length > 32) return "A dependency name can be at most 32 characters.";
            var link = dto.DownloadLink?.Trim() ?? "";
            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return "The download link must be an http or https address.";
            var logo = dto.LogoUrl?.Trim() ?? "";
            if (logo != "" && (!Uri.TryCreate(logo, UriKind.Absolute, out var logoUri) || (logoUri.Scheme != Uri.UriSchemeHttp && logoUri.Scheme != Uri.UriSchemeHttps)))
                return "The logo must be an http or https address.";
            var icon = dto.Icon?.Trim() ?? "";
            if (icon != "" && !IconName.IsMatch(icon))
                return "The icon must be an icon name such as mdi-puzzle.";
            return null;
        }

        private static readonly System.Text.RegularExpressions.Regex IconName = new("^mdi-[a-z0-9-]{1,60}$");

        private static string? CleanLogo(string? logoUrl) => string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl.Trim();

        private Task<bool> NameTakenAsync(string name, int? exceptId) =>
            _context.Dependencies.AnyAsync(d => d.DependencyId != exceptId && d.Name.ToLower() == name.ToLower());

        [HttpGet]
        [Authorize]
        public async Task<ActionResult<List<AdminDependencyDto>>> GetDependencies()
        {
            if (!await IsAdminAsync()) return Forbid();

            var plugins = await _context.Plugins
                .Where(p => p.DependencyId != null)
                .OrderBy(p => p.PluginId)
                .Select(p => new { p.DependencyId, p.PluginId, p.Name })
                .ToListAsync();
            var counts = await _context.MovesetDependencies
                .GroupBy(md => md.DependencyId)
                .Select(g => new { DependencyId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DependencyId, x => x.Count);
            var dependencies = await _context.Dependencies.AsNoTracking().ToListAsync();

            return Ok(dependencies
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .Select(d =>
                {
                    var plugin = plugins.FirstOrDefault(p => p.DependencyId == d.DependencyId);
                    return new AdminDependencyDto
                    {
                        DependencyId = d.DependencyId,
                        Name = d.Name,
                        DownloadLink = d.DownloadLink,
                        LogoUrl = d.LogoUrl,
                        Icon = d.Icon,
                        PluginId = plugin?.PluginId,
                        PluginName = plugin?.Name,
                        MovesetCount = counts.GetValueOrDefault(d.DependencyId)
                    };
                })
                .ToList());
        }

        [HttpPost]
        [Authorize]
        public async Task<ActionResult<AdminDependencyDto>> CreateDependency(SaveDependencyDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            var error = Validate(dto);
            if (error != null) return BadRequest(error);
            var name = dto.Name.Trim();
            if (await NameTakenAsync(name, null)) return Conflict($"A dependency named '{name}' already exists.");

            var dependency = new Dependency { Name = name, DownloadLink = dto.DownloadLink.Trim(), LogoUrl = CleanLogo(dto.LogoUrl), Icon = CleanLogo(dto.Icon) };
            _context.Dependencies.Add(dependency);
            await _context.SaveChangesAsync();

            return Ok(new AdminDependencyDto { DependencyId = dependency.DependencyId, Name = dependency.Name, DownloadLink = dependency.DownloadLink, LogoUrl = dependency.LogoUrl, Icon = dependency.Icon });
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> UpdateDependency(int id, SaveDependencyDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            var dependency = await _context.Dependencies.FindAsync(id);
            if (dependency == null) return NotFound();

            var error = Validate(dto);
            if (error != null) return BadRequest(error);
            var name = dto.Name.Trim();
            if (await NameTakenAsync(name, id)) return Conflict($"A dependency named '{name}' already exists.");

            dependency.Name = name;
            dependency.DownloadLink = dto.DownloadLink.Trim();
            dependency.LogoUrl = CleanLogo(dto.LogoUrl);
            dependency.Icon = CleanLogo(dto.Icon);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> DeleteDependency(int id)
        {
            if (!await IsAdminAsync()) return Forbid();

            var dependency = await _context.Dependencies.FindAsync(id);
            if (dependency == null) return NotFound();

            // Do not allow a delete if a moveset still uses it
            var usedBy = await _context.MovesetDependencies.CountAsync(md => md.DependencyId == id);
            if (usedBy > 0)
                return Conflict($"{usedBy} moveset{(usedBy == 1 ? " lists" : "s list")} this dependency. Remove it from them first.");

            foreach (var plugin in await _context.Plugins.Where(p => p.DependencyId == id).ToListAsync())
                plugin.DependencyId = null;
            _context.Dependencies.Remove(dependency);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
