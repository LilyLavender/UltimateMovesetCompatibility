using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using CustomCharInfo.server.Models;

namespace CustomCharInfo.server.Data
{
    public class AppDbContext : DbContext, IDataProtectionKeyContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // Main data
        public DbSet<Moveset> Movesets { get; set; }
        public DbSet<Dependency> Dependencies { get; set; }
        public DbSet<MovesetDependency> MovesetDependencies { get; set; }
        public DbSet<Modder> Modders { get; set; }
        public DbSet<MovesetModder> MovesetModders { get; set; }
        public DbSet<MovesetModderRole> MovesetModderRoles { get; set; }
        public DbSet<ContributionRole> ContributionRoles { get; set; }
        public DbSet<MovesetEditor> MovesetEditors { get; set; }
        public DbSet<MovesetAdminNote> MovesetAdminNotes { get; set; }
        public DbSet<Article> Articles { get; set; }
        public DbSet<MovesetArticle> MovesetArticles { get; set; }
        public DbSet<Hook> Hooks { get; set; }
        public DbSet<MovesetHook> MovesetHooks { get; set; }
        public DbSet<MovesetConstant> MovesetConstants { get; set; }
        public DbSet<MovesetMedia> MovesetMedia { get; set; }
        public DbSet<FundingSettings> FundingSettings { get; set; }
        public DbSet<FundingMonthlyCost> FundingMonthlyCosts { get; set; }
        public DbSet<FundingEntry> FundingEntries { get; set; }
        public DbSet<KofiPayment> KofiPayments { get; set; }
        public DbSet<HookableStatus> HookableStatuses { get; set; }
        public DbSet<GameVersion> GameVersions { get; set; }
        public DbSet<GameVersionShift> GameVersionShifts { get; set; }
        public DbSet<HookOffset> HookOffsets { get; set; }
        public DbSet<VtableSlot> VtableSlots { get; set; }
        public DbSet<OffsetState> OffsetStates { get; set; }
        public DbSet<VanillaChar> VanillaChars { get; set; }
        public DbSet<ReleaseState> ReleaseStates { get; set; }
        public DbSet<Series> Series { get; set; }
        public DbSet<BlogPost> BlogPosts { get; set; }
        public DbSet<BannerImage> BannerImages { get; set; }
        public DbSet<Plugin> Plugins { get; set; }
        public DbSet<PluginVersion> PluginVersions { get; set; }
        public DbSet<UnknownPluginHash> UnknownPluginHashes { get; set; }
        public DbSet<WatchedRepo> WatchedRepos { get; set; }

        // Users
        public DbSet<ApplicationUser> Users { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<UserIpAddress> UserIpAddresses { get; set; }

        // Data Protection key ring. Signs Identity password reset tokens
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

        // Likes
        public DbSet<MovesetLike> MovesetLikes { get; set; }
        public DbSet<BlogLike> BlogLikes { get; set; }

        // Compatibility
        public DbSet<CompatibilityReport> CompatibilityReports { get; set; }

        // Admin
        public DbSet<ActionLog> ActionLogs { get; set; }
        public DbSet<ItemType> ItemTypes { get; set; }
        public DbSet<AcceptanceState> AcceptanceStates { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ApplicationUser>().ToTable("ApplicationUser");
            
            // Data
            modelBuilder.Entity<MovesetDependency>()
                .HasKey(md => new { md.MovesetId, md.DependencyId });

            modelBuilder.Entity<MovesetModder>()
                .HasKey(mm => new { mm.MovesetId, mm.ModderId });

            modelBuilder.Entity<MovesetModder>()
                .Property(mm => mm.ShowOnCard)
                .HasDefaultValue(true);

            modelBuilder.Entity<Moveset>()
                .Property(m => m.IsSlottable)
                .HasDefaultValue(true);

            modelBuilder.Entity<MovesetModderRole>()
                .HasKey(r => new { r.MovesetId, r.ModderId, r.ContributionRoleId });

            modelBuilder.Entity<MovesetModderRole>()
                .HasOne(r => r.MovesetModder)
                .WithMany(mm => mm.Roles)
                .HasForeignKey(r => new { r.MovesetId, r.ModderId });

            modelBuilder.Entity<MovesetEditor>()
                .HasKey(me => new { me.MovesetId, me.ModderId });

            modelBuilder.Entity<MovesetArticle>()
                .HasKey(ma => new { ma.MovesetId, ma.ArticleId });

            modelBuilder.Entity<MovesetHook>()
                .HasKey(mh => new { mh.MovesetId, mh.HookId });

            modelBuilder.Entity<MovesetConstant>()
                .HasIndex(mc => new { mc.MovesetId, mc.Kind, mc.Value })
                .IsUnique();

            modelBuilder.Entity<KofiPayment>()
                .HasIndex(p => p.MessageId)
                .IsUnique();

            modelBuilder.Entity<FundingMonthlyCost>()
                .HasIndex(c => c.EffectiveMonth)
                .IsUnique();

            modelBuilder.Entity<MovesetMedia>()
                .HasOne(mm => mm.Moveset)
                .WithMany(m => m.MovesetMedia)
                .HasForeignKey(mm => mm.MovesetId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MovesetConstant>()
                .HasOne(mc => mc.Moveset)
                .WithMany(m => m.MovesetConstants)
                .HasForeignKey(mc => mc.MovesetId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MovesetLike>()
                .HasKey(ml => new { ml.MovesetId, ml.UserId });

            modelBuilder.Entity<BlogLike>()
                .HasKey(bl => new { bl.BlogPostId, bl.UserId });

            modelBuilder.Entity<Moveset>()
                .HasOne(m => m.VanillaChar)
                .WithMany()
                .HasForeignKey(m => m.VanillaCharInternalName);

            modelBuilder.Entity<Article>()
                .HasOne(a => a.VanillaChar)
                .WithMany()
                .HasForeignKey(a => a.VanillaCharInternalName);

            modelBuilder.Entity<Modder>()
                .HasOne(m => m.User)
                .WithOne(u => u.Modder)
                .HasForeignKey<Modder>(m => m.UserId)
                .IsRequired(false);

            modelBuilder.Entity<BlogPost>()
                .HasOne(b => b.User)
                .WithMany()
                .HasForeignKey(b => b.UserId);

            // DB-level backstop for the client-side uniqueness pre-check in SeriesForm.vue,
            // which is check-then-act and can't prevent a genuine race on its own.
            modelBuilder.Entity<Series>()
                .HasIndex(s => s.SeriesName)
                .IsUnique();

            // Hook offsets are unique per game version, not on Hooks.Offset itself:
            // applying a version can move one hook onto the address another is leaving in the same batch.
            modelBuilder.Entity<HookOffset>()
                .HasKey(ho => new { ho.HookId, ho.GameVersionId });

            modelBuilder.Entity<HookOffset>()
                .HasIndex(ho => new { ho.GameVersionId, ho.Offset })
                .IsUnique();

            modelBuilder.Entity<HookOffset>()
                .HasOne(ho => ho.Hook)
                .WithMany(h => h.HookOffsets)
                .HasForeignKey(ho => ho.HookId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HookOffset>()
                .HasOne(ho => ho.GameVersion)
                .WithMany(gv => gv.HookOffsets)
                .HasForeignKey(ho => ho.GameVersionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HookOffset>()
                .HasOne(ho => ho.SetBy)
                .WithMany()
                .HasForeignKey(ho => ho.SetByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<GameVersion>()
                .HasIndex(gv => gv.Name)
                .IsUnique();

            modelBuilder.Entity<VtableSlot>()
                .HasIndex(vs => new { vs.Target, vs.SlotIndex })
                .IsUnique();

            modelBuilder.Entity<Hook>()
                .HasOne(h => h.VtableSlot)
                .WithMany()
                .HasForeignKey(h => h.VtableSlotId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Hook>()
                .HasOne(h => h.VanillaChar)
                .WithMany()
                .HasForeignKey(h => h.VanillaCharInternalName)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Hook>()
                .HasOne(h => h.Article)
                .WithMany()
                .HasForeignKey(h => h.ArticleId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<GameVersion>()
                .HasIndex(gv => gv.SortOrder)
                .IsUnique();

            modelBuilder.Entity<GameVersion>()
                .HasOne(gv => gv.CreatedBy)
                .WithMany()
                .HasForeignKey(gv => gv.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<GameVersionShift>()
                .HasIndex(s => new { s.FromGameVersionId, s.ToGameVersionId, s.RangeStart })
                .IsUnique();

            modelBuilder.Entity<GameVersionShift>()
                .HasOne(s => s.FromGameVersion)
                .WithMany()
                .HasForeignKey(s => s.FromGameVersionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<GameVersionShift>()
                .HasOne(s => s.ToGameVersion)
                .WithMany()
                .HasForeignKey(s => s.ToGameVersionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Qualified because the OffsetStates DbSet above shadows the static class of the same name here.
            modelBuilder.Entity<OffsetState>().HasData(
                new OffsetState { OffsetStateId = Models.OffsetStates.Confirmed, Name = "Confirmed" },
                new OffsetState { OffsetStateId = Models.OffsetStates.Generated, Name = "Generated" },
                new OffsetState { OffsetStateId = Models.OffsetStates.CarriedForward, Name = "Carried Forward" });

            // Qualified for the same reason as OffsetStates above.
            modelBuilder.Entity<ContributionRole>().HasData(
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Coding, Name = "Coding" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Animation, Name = "Animation" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Modelling, Name = "Modelling" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Rendering, Name = "Rendering" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Sounds, Name = "Sounds" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Effects, Name = "Effects" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.ConceptDesign, Name = "Concept/Design" },
                new ContributionRole { ContributionRoleId = Models.ContributionRoles.Other, Name = "Other" });

            // Action Logs
            modelBuilder.Entity<ActionLog>()
                .HasOne(al => al.User)
                .WithMany()
                .HasForeignKey(al => al.UserId);

            modelBuilder.Entity<ActionLog>()
                .HasOne(al => al.ItemType)
                .WithMany(it => it.ActionLogs)
                .HasForeignKey(al => al.ItemTypeId);

            modelBuilder.Entity<ActionLog>()
                .HasOne(al => al.AcceptanceState)
                .WithMany(ass => ass.ActionLogs)
                .HasForeignKey(al => al.AcceptanceStateId);
            
            // Admin notes: one per moveset, gone with the moveset, editor link cleared if that user is deleted.
            // No navigation from Moveset on purpose, so the note can never ride along in a public projection.
            modelBuilder.Entity<MovesetAdminNote>()
                .HasOne<Moveset>()
                .WithMany()
                .HasForeignKey(n => n.MovesetId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MovesetAdminNote>()
                .HasOne(n => n.UpdatedBy)
                .WithMany()
                .HasForeignKey(n => n.UpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // Compatibility Reports
            modelBuilder.Entity<CompatibilityReport>()
                .HasOne<Moveset>()
                .WithMany()
                .HasForeignKey(cr => cr.MovesetId1)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CompatibilityReport>()
                .HasOne<Moveset>()
                .WithMany()
                .HasForeignKey(cr => cr.MovesetId2)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CompatibilityReport>()
                .HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(cr => cr.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Backstop for the check-then-act dedup logic in CompatibilityController.SubmitReport
            modelBuilder.Entity<CompatibilityReport>()
                .HasIndex(cr => new { cr.MovesetId1, cr.MovesetId2, cr.UserId })
                .IsUnique();

            // Refresh tokens are looked up by Token on every refresh request
            modelBuilder.Entity<RefreshToken>()
                .HasIndex(rt => rt.Token)
                .IsUnique();

            modelBuilder.Entity<RefreshToken>()
                .HasIndex(rt => rt.UserId);

            // Unique IPs per user, upserted on each hit rather than kept as full history.
            modelBuilder.Entity<UserIpAddress>()
                .HasIndex(uip => new { uip.UserId, uip.IpAddress })
                .IsUnique();

            modelBuilder.Entity<UserIpAddress>()
                .HasOne(uip => uip.User)
                .WithMany()
                .HasForeignKey(uip => uip.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // ItemId is polymorphic (meaning depends on ItemTypeId), so it can't be a real FK,
            // but it's queried by value in every action-log lookup.
            modelBuilder.Entity<ActionLog>()
                .HasIndex(al => al.ItemId);

            // User Roles
            modelBuilder.Entity<UserType>()
                .HasMany(u => u.Users)
                .WithOne(u => u.UserType)
                .HasForeignKey(u => u.UserTypeId);

            // Plugins
            modelBuilder.Entity<Plugin>()
                .HasOne(p => p.Moveset)
                .WithMany()
                .HasForeignKey(p => p.MovesetId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Plugin>()
                .HasOne(p => p.Dependency)
                .WithMany()
                .HasForeignKey(p => p.DependencyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Plugin>()
                .HasOne(p => p.OwnerModder)
                .WithMany()
                .HasForeignKey(p => p.OwnerModderId)
                .OnDelete(DeleteBehavior.Restrict);

            // A Plugin is attached to at most one of MovesetId/DependencyId (case 1 xor case 2);
            // neither set means "other" (case 3).
            modelBuilder.Entity<Plugin>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_Plugin_SingleAttachment",
                    "(CASE WHEN \"MovesetId\" IS NOT NULL THEN 1 ELSE 0 END) + (CASE WHEN \"DependencyId\" IS NOT NULL THEN 1 ELSE 0 END) <= 1"));

            modelBuilder.Entity<PluginVersion>()
                .HasOne(pv => pv.Plugin)
                .WithMany(p => p.PluginVersions)
                .HasForeignKey(pv => pv.PluginId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PluginVersion>()
                .HasOne(pv => pv.SubmittedByUser)
                .WithMany()
                .HasForeignKey(pv => pv.SubmittedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Globally unique. One hash identifies exactly one build of one plugin,
            // and is the lookup key for the public identify endpoint.
            modelBuilder.Entity<PluginVersion>()
                .HasIndex(pv => pv.Hash)
                .IsUnique();

            modelBuilder.Entity<UnknownPluginHash>()
                .HasIndex(u => u.Hash)
                .IsUnique();

            // Repos admins recheck for plugin releases. Case-insensitive uniqueness is enforced in the controller,
            // since GitHub names are case-insensitive but Postgres indexes are not.
            modelBuilder.Entity<WatchedRepo>()
                .HasIndex(w => new { w.Owner, w.Repo })
                .IsUnique();

            modelBuilder.Entity<WatchedRepo>()
                .HasOne(w => w.AddedBy)
                .WithMany()
                .HasForeignKey(w => w.AddedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // ItemTypeId 5, following the same numbering as the AddHookItemType migration (id 4).
            modelBuilder.Entity<ItemType>()
                .HasData(new ItemType { ItemTypeId = 5, ItemTypeName = "Plugin" });
        }
    }
}
