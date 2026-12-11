// Create, update, delete, and per-user actions on movesets.
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Helpers;
using Microsoft.AspNetCore.Authorization;
using Npgsql;

namespace CustomCharInfo.server.Controllers
{
    public partial class MovesetController
    {
        private static string? DuplicateRowError(CreateMovesetDto dto)
        {
            if (dto.Hooks != null && dto.Hooks.Select(h => h.HookId).Distinct().Count() != dto.Hooks.Count)
                return "A hook is listed more than once.";
            if (dto.Articles != null && dto.Articles.Select(a => a.ArticleId).Distinct().Count() != dto.Articles.Count)
                return "An article is listed more than once.";
            return null;
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<Moveset>> PostMoveset(CreateMovesetDto dto)
        {
            var userFromId = await _userManager.GetRequesterAsync(_context, User);
            if (!userFromId.IsModder())
                return Forbid();

            var credits = MovesetCredits.FromDto(dto);
            var creditError = MovesetCredits.Validate(credits);
            if (creditError != null)
                return BadRequest(creditError);

            var dionysusError = MovesetDionysus.Normalize(dto);
            if (dionysusError != null)
                return BadRequest(dionysusError);

            var duplicateError = DuplicateRowError(dto);
            if (duplicateError != null)
                return BadRequest(duplicateError);

            var hookMethodError = await HookVtables.ValidateMethodsAsync(_context, dto.Hooks);
            if (hookMethodError != null)
                return BadRequest(hookMethodError);

            if (string.IsNullOrWhiteSpace(dto.SlottedId) || dto.SlottedId.Any(char.IsDigit))
                return BadRequest("SlottedId is required and cannot contain digits.");

            var normalizedSlottedId = dto.SlottedId.Trim();
            var slottedIdTaken = await _context.Movesets
                .AnyAsync(m => m.SlottedId.ToLower() == normalizedSlottedId.ToLower());
            if (slottedIdTaken)
                return Conflict("A moveset with this SlottedId already exists.");

            var constants = MovesetConstants.Build(dto.Constants, out var constantError);
            if (constants == null)
                return BadRequest(constantError);

            var gallery = MovesetGallery.Build(dto.Gallery, out var galleryError);
            if (gallery == null)
                return BadRequest(galleryError);
            foreach (var item in gallery) item.CreatedAt = DateTime.UtcNow;

            var moveset = new Moveset
            {
                MovesetMedia = gallery,
                MovesetConstants = constants,
                MovesetModders = MovesetCredits.ToEntities(credits),
                MovesetEditors = BuildEditors(dto, credits),
                MovesetDependencies = dto.DependencyIds?.Select(id => new MovesetDependency { DependencyId = id }).ToList() ?? new List<MovesetDependency>(),
                MovesetHooks = dto.Hooks?.Select((h, i) => new MovesetHook
                {
                    HookId = h.HookId,
                    Description = h.Description,
                    Edition = h.Edition,
                    SlotHookUnderDionysus = h.SlotHookUnderDionysus,
                    Method = h.Method,
                    SortOrder = i
                }).ToList() ?? new List<MovesetHook>(),
                MovesetArticles = dto.Articles?.Select((a, i) => new MovesetArticle
                {
                    ArticleId = a.ArticleId,
                    ModdedName = a.ModdedName,
                    Description = a.Description,
                    Edition = a.Edition,
                    SortOrder = i
                }).ToList() ?? new List<MovesetArticle>()
            };

            MovesetMapper.ApplyScalars(moveset, dto);

            _context.Movesets.Add(moveset);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // The AnyAsync check above is check-then-act; this catches a genuine race against
                // the unique index on SlottedId as a backstop.
                return Conflict("A moveset with this SlottedId already exists.");
            }

            // Log action
            int newState = userFromId.IsAdmin() ? AcceptanceStates.AutoAccepted : AcceptanceStates.PendingAdminHard;
            _context.ActionLogs.Add(new ActionLog
            {
                UserId = userFromId.Id,
                ItemTypeId = ItemTypes.Moveset,
                ItemId = moveset.MovesetId,
                AcceptanceStateId = newState,
                Notes = dto.Notes ?? "",
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetMoveset), new { idOrSlottedId = moveset.MovesetId }, moveset);
        }

        // Attaches an image uploaded just after a create, without writing an ActionLog entry or affecting review state.
        // Completes the create->upload->attach sequence started by PostMoveset.
        // Only fills the field if it's still empty,
        // so it can't be reused to swap an existing image without going through the normal reviewed edit path.
        [Authorize]
        [HttpPatch("{id}/images")]
        public async Task<IActionResult> PatchMovesetImages(int id, [FromBody] MovesetImagesDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (user == null)
                return Forbid();

            var moveset = await _context.Movesets
                .Include(m => m.MovesetModders)
                .Include(m => m.MovesetEditors)
                .Include(m => m.MovesetMedia)
                .FirstOrDefaultAsync(m => m.MovesetId == id);
            if (moveset == null)
                return NotFound();

            if (!user.IsAdmin() && !MovesetAccess.CanEdit(moveset, user.ModderId))
                return Forbid();

            if (dto.Gallery != null)
            {
                var gallery = MovesetGallery.Build(dto.Gallery, out var galleryError);
                if (gallery == null)
                    return BadRequest(galleryError);
                if (moveset.MovesetMedia.Any(m => gallery.All(g => g.Url != m.Url)))
                    return Conflict("This request can add gallery items but not remove them; use the full update endpoint.");
                MovesetGallery.Sync(moveset, gallery, DateTime.UtcNow);
            }

            if (dto.ThumbhImageUrl != null)
            {
                if (!string.IsNullOrEmpty(moveset.ThumbhImageUrl))
                    return Conflict("ThumbhImageUrl is already set; use the full update endpoint to change it.");
                moveset.ThumbhImageUrl = dto.ThumbhImageUrl;
            }

            if (dto.MovesetHeroImageUrl != null)
            {
                if (!string.IsNullOrEmpty(moveset.MovesetHeroImageUrl))
                    return Conflict("MovesetHeroImageUrl is already set; use the full update endpoint to change it.");
                moveset.MovesetHeroImageUrl = dto.MovesetHeroImageUrl;
            }

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize]
        [HttpPost("set-admin-picks")]
        public async Task<IActionResult> SetAdminPicks([FromBody] List<int> adminPickIds)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            adminPickIds ??= new List<int>();

            // Fetch all movesets
            var movesets = await _context.Movesets.ToListAsync();
            foreach (var moveset in movesets)
            {
                moveset.AdminPick = adminPickIds.Contains(moveset.MovesetId);
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Admin picks updated successfully",
                adminPickIds
            });
        }

        // Sets order of Home page's Upcoming releases
        [Authorize]
        [HttpPost("set-upcoming-order")]
        public async Task<IActionResult> SetUpcomingOrder([FromBody] SetUpcomingOrderDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            var ids = dto?.MovesetIds ?? new List<int>();
            if (ids.Distinct().Count() != ids.Count)
                return BadRequest("Duplicate movesets in request.");

            var movesets = await _context.Movesets
                .Where(m => m.UpcomingSortOrder != null || ids.Contains(m.MovesetId))
                .ToListAsync();
            if (ids.Any(id => movesets.All(m => m.MovesetId != id)))
                return NotFound("One or more movesets do not exist.");

            foreach (var moveset in movesets)
            {
                var index = ids.IndexOf(moveset.MovesetId);
                moveset.UpcomingSortOrder = index < 0 ? null : index + 1;
            }

            await _context.SaveChangesAsync();
            return Ok(new { MovesetIds = ids });
        }

        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutMoveset(int id, CreateMovesetDto dto)
        {
            var userId = _userManager.GetUserId(User);
            var user = await _userManager.GetRequesterSummaryAsync(_context, User);

            // Admins may edit without a modder profile. Everyone else needs one to be credited or an editor.
            if (user == null || (user.ModderId == null && !user.IsAdmin))
                return Forbid();

            var moveset = await _context.Movesets
                .Include(m => m.MovesetModders)
                    .ThenInclude(mm => mm.Roles)
                .Include(m => m.MovesetEditors)
                .Include(m => m.MovesetDependencies)
                .Include(m => m.MovesetHooks)
                .Include(m => m.MovesetArticles)
                .Include(m => m.MovesetConstants)
                .Include(m => m.MovesetMedia)
                .FirstOrDefaultAsync(m => m.MovesetId == id);

            if (moveset == null)
                return NotFound();

            // Credited modders, editors, and admins may edit. Only credited modders, full-access editors, and admins may change who is on it.
            if (!user.IsAdmin && !MovesetAccess.CanEdit(moveset, user.ModderId))
                return Forbid();

            var credits = MovesetCredits.FromDto(dto);
            var newEditors = BuildEditors(dto, credits);
            if (!user.IsAdmin && !MovesetAccess.CanManageMembers(moveset, user.ModderId))
            {
                // Roles and the card flag belong to the member list, so a partial editor may not touch them either.
                bool moddersChanged = !MovesetCredits.SameMembers(moveset.MovesetModders, credits);
                bool editorsChanged = !moveset.MovesetEditors.Select(me => (me.ModderId, me.FullAccess)).ToHashSet()
                    .SetEquals(newEditors.Select(me => (me.ModderId, me.FullAccess)));
                if (moddersChanged || editorsChanged)
                    return Forbid();
            }

            var latestLog = await _context.ActionLogs
                .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == id)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            var creditError = MovesetCredits.Validate(credits);
            if (creditError != null)
                return BadRequest(creditError);

            if (dto.DependencyIds == null || dto.Hooks == null || dto.Articles == null)
            {
                return BadRequest("DependencyIds, Hooks, and Articles must be present (even if empty).");
            }

            var dionysusError = MovesetDionysus.Normalize(dto);
            if (dionysusError != null)
                return BadRequest(dionysusError);

            var duplicateError = DuplicateRowError(dto);
            if (duplicateError != null)
                return BadRequest(duplicateError);

            var hookMethodError = await HookVtables.ValidateMethodsAsync(_context, dto.Hooks);
            if (hookMethodError != null)
                return BadRequest(hookMethodError);

            List<MovesetConstant>? constants = null;
            if (dto.Constants != null)
            {
                constants = MovesetConstants.Build(dto.Constants, out var constantError);
                if (constants == null)
                    return BadRequest(constantError);
            }

            List<MovesetMedia>? gallery = null;
            if (dto.Gallery != null)
            {
                gallery = MovesetGallery.Build(dto.Gallery, out var galleryError);
                if (gallery == null)
                    return BadRequest(galleryError);
            }

            if (string.IsNullOrWhiteSpace(dto.SlottedId) || dto.SlottedId.Any(char.IsDigit))
                return BadRequest("SlottedId is required and cannot contain digits.");

            var normalizedSlottedId = dto.SlottedId.Trim();
            var slottedIdTaken = await _context.Movesets
                .AnyAsync(m => m.MovesetId != id && m.SlottedId.ToLower() == normalizedSlottedId.ToLower());
            if (slottedIdTaken)
                return Conflict("A moveset with this SlottedId already exists.");

            bool keyDetailsChanged =
                moveset.ModdedCharName != dto.ModdedCharName ||
                moveset.SlottedId != dto.SlottedId ||
                moveset.ReplacementId != dto.ReplacementId;

            var diff = await MovesetDiffBuilder.BuildAsync(_context, moveset, dto, credits, constants, gallery);

            MovesetMapper.ApplyScalars(moveset, dto);

            // Sync (i know that guy!!) Modders
            _context.MovesetModders.RemoveRange(moveset.MovesetModders);
            moveset.MovesetModders = MovesetCredits.ToEntities(credits, id);

            // Sync Editors
            _context.MovesetEditors.RemoveRange(moveset.MovesetEditors);
            foreach (var editor in newEditors) editor.MovesetId = id;
            moveset.MovesetEditors = newEditors;

            // Sync Dependencies
            _context.MovesetDependencies.RemoveRange(moveset.MovesetDependencies);
            moveset.MovesetDependencies = dto.DependencyIds
                .Select(did => new MovesetDependency { MovesetId = id, DependencyId = did })
                .ToList();

            // Sync Hooks
            _context.MovesetHooks.RemoveRange(moveset.MovesetHooks);
            moveset.MovesetHooks = dto.Hooks
                .Select((h, i) => new MovesetHook
                {
                    MovesetId = id,
                    HookId = h.HookId,
                    Description = h.Description,
                    Edition = h.Edition,
                    SlotHookUnderDionysus = h.SlotHookUnderDionysus,
                    Method = h.Method,
                    SortOrder = i
                })
                .ToList();

            // Sync Constants
            if (constants != null)
            {
                _context.MovesetConstants.RemoveRange(moveset.MovesetConstants);
                foreach (var constant in constants) constant.MovesetId = id;
                moveset.MovesetConstants = constants;
            }

            // Sync Gallery
            if (gallery != null)
                MovesetGallery.Sync(moveset, gallery, DateTime.UtcNow);

            // Sync Articles
            _context.MovesetArticles.RemoveRange(moveset.MovesetArticles);
            moveset.MovesetArticles = dto.Articles
                .Select((a, i) => new MovesetArticle
                {
                    MovesetId = id,
                    ArticleId = a.ArticleId,
                    ModdedName = a.ModdedName,
                    Description = a.Description,
                    Edition = a.Edition,
                    SortOrder = i
                })
                .ToList();

            // Log action
            // Rejected stays rejected until an admin acts; admins auto-accept; key-field edits and already-hidden items go hard; everything else is soft.
            int newState =
                latestLog?.AcceptanceStateId == AcceptanceStates.Rejected
                    ? AcceptanceStates.Rejected
                    : user.IsAdmin
                        ? AcceptanceStates.AutoAccepted
                        : keyDetailsChanged
                            ? AcceptanceStates.PendingAdminHard
                            : latestLog != null && AcceptanceStates.Hard.Contains(latestLog.AcceptanceStateId)
                                ? AcceptanceStates.PendingAdminHard
                                : AcceptanceStates.PendingAdminSoft;


            _context.ActionLogs.Add(new ActionLog
            {
                UserId = userId,
                ItemTypeId = ItemTypes.Moveset,
                ItemId = id,
                AcceptanceStateId = newState,
                Notes = dto.Notes ?? "",
                Diff = diff,
                CreatedAt = DateTime.UtcNow
            });

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // The AnyAsync check above is check-then-act; this catches a genuine race against
                // the unique index on SlottedId as a backstop.
                return Conflict("A moveset with this SlottedId already exists.");
            }

            return NoContent();
        }

        // Editors from the request, minus anyone who is also a credited modder, deduplicated by modder.
        private static List<MovesetEditor> BuildEditors(CreateMovesetDto dto, List<CreditSpec> credits)
        {
            var credited = credits.Select(c => c.ModderId).ToHashSet();
            return (dto.Editors ?? new List<MovesetEditorDto>())
                .Where(e => !credited.Contains(e.ModderId))
                .GroupBy(e => e.ModderId)
                .Select(g => new MovesetEditor { ModderId = g.Key, FullAccess = g.Any(e => e.FullAccess) })
                .ToList();
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteMoveset(int id)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            var moveset = await _context.Movesets.FindAsync(id);
            if (moveset == null)
                return NotFound();

            // CompatibilityReports have a Restrict FK to Moveset (AppDbContext.cs),
            // so they'd block this delete with a DbUpdateException unless removed first.
            // Everything else (MovesetLikes/Modders/Hooks/Articles/Dependencies) cascades via EF's default convention,
            // confirmed in CascadeDeleteTests. Plugins (case 1, moveset-attached) cascade too, via an
            // explicit OnDelete(Cascade) in AppDbContext since Plugin.MovesetId is nullable and EF's
            // default for an optional FK is SetNull, not cascade.
            // ActionLogs referencing this moveset are left in place as an audit trail;
            // the frontend already tolerates a missing item there.
            using var transaction = await _context.Database.BeginTransactionAsync();

            var reports = await _context.CompatibilityReports
                .Where(cr => cr.MovesetId1 == id || cr.MovesetId2 == id)
                .ToListAsync();
            _context.CompatibilityReports.RemoveRange(reports);

            _context.Movesets.Remove(moveset);
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            return NoContent();
        }

        [Authorize]
        [HttpPost("{id}/like")]
        public async Task<IActionResult> ToggleLike(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Forbid();

            var moveset = await _context.Movesets.FindAsync(id);
            if (moveset == null) return NotFound();

            var existing = await _context.MovesetLikes
                .FirstOrDefaultAsync(ml => ml.MovesetId == id && ml.UserId == userId);

            if (existing != null)
                _context.MovesetLikes.Remove(existing);
            else
                _context.MovesetLikes.Add(new MovesetLike { MovesetId = id, UserId = userId, CreatedAt = DateTime.UtcNow });

            await _context.SaveChangesAsync();

            var likeCount = await _context.MovesetLikes.CountAsync(ml => ml.MovesetId == id);
            return Ok(new { likeCount, userLiked = existing == null });
        }
    }
}
