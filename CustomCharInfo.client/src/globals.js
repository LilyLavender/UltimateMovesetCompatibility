export const GB_PAGE_URL = 'https://gamebanana.com/mods/'
export const GB_WIP_URL = 'https://gamebanana.com/wips/'
export const GB_MEMBER_URL = 'https://gamebanana.com/members/'
export const MODS_WIKI_URL = 'https://smashmods.choille.name/wiki/'

// Mirrors the `allowedTypes` dimension requirements enforced server-side in UploadController.cs
export const IMAGE_UPLOAD_SPECS = {
  thumb_h: { width: 340, height: 82 },
  moveset_hero: { width: 1200, height: 1200 },
  series_icon: { width: 800, height: 800 },
}

// Mirrors ApplicationUser.UserTypeId server-side (seeded in UserType lookup table)
export const UserType = Object.freeze({
  User: 1,
  Modder: 2,
  Admin: 3,
  SuperAdmin: 4,
})

export const USER_TYPE_NAMES = Object.freeze({
  [UserType.User]: 'User',
  [UserType.Modder]: 'Modder',
  [UserType.Admin]: 'Admin',
  [UserType.SuperAdmin]: 'Admin',
})

// Mirrors AcceptanceState.AcceptanceStateId server-side (seeded in AcceptanceState lookup table).
// Names follow the soft/hard review-edit model documented in ActionLogItem.vue's acceptanceStyle
// map and MovesetController's newState comments: a "soft" edit stays visible while pending; a
// "hard" edit is hidden until an admin acts on it. States 1/2 await admin action; 3/4 are the
// outcome shown to the submitter after a soft/hard edit is acted on.
export const AcceptanceState = Object.freeze({
  PendingAdminSoft: 1,
  PendingAdminHard: 2,
  PendingUserSoft: 3,
  PendingUserHard: 4,
  Accepted: 5,
  Rejected: 6,
  AutoAccepted: 7,
})

// Groups for "is it one of these" checks. Mirror AcceptanceStates.* on the backend.
export const PENDING_ADMIN_STATES = [
  AcceptanceState.PendingAdminSoft,
  AcceptanceState.PendingAdminHard,
]
export const PENDING_USER_STATES = [
  AcceptanceState.PendingUserSoft,
  AcceptanceState.PendingUserHard,
]
export const SOFT_STATES = [AcceptanceState.PendingAdminSoft, AcceptanceState.PendingUserSoft]
export const HARD_STATES = [AcceptanceState.PendingAdminHard, AcceptanceState.PendingUserHard]
export const ANY_ACCEPTED_STATES = [AcceptanceState.Accepted, AcceptanceState.AutoAccepted]
export const ALL_ACCEPTANCE_STATES = Object.values(AcceptanceState)

// AcceptanceState values under which a moveset/modder/series is hidden from non-owners
export const BLOCKED_ACCEPTANCE_STATES = [
  AcceptanceState.PendingAdminHard,
  AcceptanceState.PendingUserHard,
  AcceptanceState.Rejected,
]

// Mirrors ItemType.ItemTypeId server-side (seeded in ItemType lookup table)
export const ItemType = Object.freeze({
  Moveset: 1,
  Modder: 2,
  Series: 3,
  Hook: 4,
  Plugin: 5,
})

// Mirrors ReleaseState.ReleaseStateId server-side (seeded in ReleaseState lookup table)
export const ReleaseState = Object.freeze({
  Released: 1,
  Upcoming: 2,
  PendingUpdate: 3,
  OpenBeta: 4,
  Deprecated: 5,
  Canceled: 6,
})

// Display names as stored in the lookup table.
// Some list endpoints return only the name, so views that filter on it compare against these.
export const RELEASE_STATE_NAMES = Object.freeze({
  [ReleaseState.Released]: 'Released',
  [ReleaseState.Upcoming]: 'Upcoming',
  [ReleaseState.PendingUpdate]: 'Pending Update',
  [ReleaseState.OpenBeta]: 'Open Beta',
  [ReleaseState.Deprecated]: 'Deprecated',
  [ReleaseState.Canceled]: 'Canceled',
})

// Mirrors HookableStatus.HookableStatusId server-side (seeded in HookableStatus lookup table)
export const HookableStatus = Object.freeze({
  Untested: 1,
  OnlyOnce: 2,
  MoreThanOnce: 3,
})

export const VtableTarget = Object.freeze({
  Fighter: 1,
  Weapon: 2,
})

export const VTABLE_TARGET_NAMES = Object.freeze({
  [VtableTarget.Fighter]: 'Fighter',
  [VtableTarget.Weapon]: 'Weapon',
})

export const HookMethod = Object.freeze({
  OffsetPatch: 0,
  SmashlineKind: 1,
  SmashlineCostume: 2,
})

export const HOOK_METHOD_NAMES = Object.freeze({
  [HookMethod.OffsetPatch]: 'Offset patch',
  [HookMethod.SmashlineKind]: 'Smashline, whole fighter',
  [HookMethod.SmashlineCostume]: 'Smashline, per costume',
})

// Mirrors OffsetState.OffsetStateId server-side (seeded in OffsetState lookup table).
// How a hook's offset for one game version was produced.
export const OffsetState = Object.freeze({
  Confirmed: 1,
  Generated: 2,
  CarriedForward: 3,
})

// Offsets the site derived when a game version was added and nobody has checked since.
export const UNVERIFIED_OFFSET_STATES = [OffsetState.Generated, OffsetState.CarriedForward]

// Display labels. The lookup row for 2 is named "Generated"; the pill says what matters to a modder.
export const OFFSET_STATE_NAMES = Object.freeze({
  [OffsetState.Confirmed]: 'Confirmed',
  [OffsetState.Generated]: 'Unconfirmed',
  [OffsetState.CarriedForward]: 'Carried forward',
})

// Mirrors ContributionRoles in LookupIds.cs: what a credited modder did on a moveset.
export const ContributionRole = Object.freeze({
  Coding: 1,
  Animation: 2,
  Modelling: 3,
  Rendering: 4,
  Sounds: 5,
  Effects: 6,
  ConceptDesign: 7,
  Other: 8,
})

export const FundingSource = Object.freeze({
  Manual: 1,
  Kofi: 2,
})

export const FUNDING_SOURCE_NAMES = Object.freeze({
  [FundingSource.Manual]: 'Manual',
  [FundingSource.Kofi]: 'Ko-fi',
})

export const KofiStatus = Object.freeze({
  Pending: 1,
  Counted: 2,
  Dismissed: 3,
})

export const KOFI_STATUS_NAMES = Object.freeze({
  [KofiStatus.Pending]: 'Pending',
  [KofiStatus.Counted]: 'Counted',
  [KofiStatus.Dismissed]: 'Dismissed',
})

export const MediaKind = Object.freeze({
  Image: 1,
  Video: 2,
})

export const GALLERY_LIMITS = Object.freeze({
  maxItems: 50,
  maxBytes: 5 * 1024 * 1024,
  maxDescription: 200,
})

export const DionysusMode = Object.freeze({
  NonDionysusOnly: 1,
  DionysusOnly: 2,
  Both: 3,
})

export const DIONYSUS_MODE_NAMES = Object.freeze({
  [DionysusMode.NonDionysusOnly]: 'Works without Dionysus only',
  [DionysusMode.DionysusOnly]: 'Works with Dionysus only',
  [DionysusMode.Both]: 'Has both releases',
})

export const Edition = Object.freeze({
  Both: 0,
  NonDionysusOnly: 1,
  DionysusOnly: 2,
})

export const EDITION_NAMES = Object.freeze({
  [Edition.Both]: 'Both releases',
  [Edition.NonDionysusOnly]: 'Non-Dionysus only',
  [Edition.DionysusOnly]: 'Dionysus only',
})

export const ConstantKind = Object.freeze({
  Flag: 1,
  Int: 2,
  Float: 3,
  Status: 4,
})

export const CONSTANT_KIND_NAMES = Object.freeze({
  [ConstantKind.Flag]: 'Flag',
  [ConstantKind.Int]: 'Int',
  [ConstantKind.Float]: 'Float',
  [ConstantKind.Status]: 'Status',
})

export const CONTRIBUTION_ROLE_NAMES = Object.freeze({
  [ContributionRole.Coding]: 'Coding',
  [ContributionRole.Animation]: 'Animation',
  [ContributionRole.Modelling]: 'Modelling',
  [ContributionRole.Rendering]: 'Rendering',
  [ContributionRole.Sounds]: 'Sounds',
  [ContributionRole.Effects]: 'Effects',
  [ContributionRole.ConceptDesign]: 'Concept/Design',
  [ContributionRole.Other]: 'Other',
})

// Display order for pickers and the creator subtitle.
export const CONTRIBUTION_ROLE_ORDER = Object.freeze([
  ContributionRole.Coding,
  ContributionRole.Animation,
  ContributionRole.Modelling,
  ContributionRole.Rendering,
  ContributionRole.Sounds,
  ContributionRole.Effects,
  ContributionRole.ConceptDesign,
  ContributionRole.Other,
])

// Roles that count on a modder's profile. Other is shown on the moveset page only.
export const PROFILE_CONTRIBUTION_ROLES = Object.freeze(
  CONTRIBUTION_ROLE_ORDER.filter((id) => id !== ContributionRole.Other)
)

// Mirrors WatchedRepoStatus in WatchedRepoDtos.cs: what the last check of a watched repo found.
export const WatchedRepoStatus = Object.freeze({
  Unchecked: 'unchecked',
  NoReleases: 'noReleases',
  NeedsUpdate: 'needsUpdate',
  UpToDate: 'upToDate',
})

export const WATCHED_REPO_STATUS_LABELS = Object.freeze({
  [WatchedRepoStatus.Unchecked]: 'Unchecked',
  [WatchedRepoStatus.NoReleases]: 'No releases',
  [WatchedRepoStatus.NeedsUpdate]: 'Needs update',
  [WatchedRepoStatus.UpToDate]: 'Up to date',
})
