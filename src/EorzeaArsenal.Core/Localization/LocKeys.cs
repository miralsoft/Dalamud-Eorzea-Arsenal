namespace EorzeaArsenal.Localization;

/// <summary>
/// Stable string keys for every user-facing UI text. Using constants instead of raw strings
/// keeps call sites typo-proof and makes missing translations easy to find (R6). Each constant
/// is the lookup key; the German/English values live in <see cref="Localizer"/>.
/// </summary>
public static class LocKeys
{
    /// <summary>Help text for the /xivarsenal command.</summary>
    public const string CommandHelp = "command.help";

    /// <summary>"Language" label.</summary>
    public const string Language = "common.language";

    /// <summary>The first language entry: follow the host, naming what that currently is (arg: its name).</summary>
    public const string LanguageFollowHost = "language.followhost";

    /// <summary>ToS notice header (R36).</summary>
    public const string TosHeader = "tos.header";

    /// <summary>ToS notice body (R36).</summary>
    public const string TosBody = "tos.body";

    /// <summary>ToS accept checkbox (R36).</summary>
    public const string TosAccept = "tos.accept";

    /// <summary>"Connected" status.</summary>
    public const string StatusConnected = "status.connected";

    /// <summary>"Not connected" status.</summary>
    public const string StatusDisconnected = "status.disconnected";

    /// <summary>API base URL label.</summary>
    public const string BaseUrlLabel = "config.baseurl.label";

    /// <summary>API base URL hint.</summary>
    public const string BaseUrlHint = "config.baseurl.hint";

    /// <summary>"Test connection" button.</summary>
    public const string TestConnection = "config.test.button";

    /// <summary>Connection-test success message (arg: protocol version).</summary>
    public const string TestOk = "config.test.ok";

    /// <summary>Connection-test failure message (arg: reason).</summary>
    public const string TestFailed = "config.test.failed";

    /// <summary>Connection-test failure: the address answers, but there is no API of ours there.</summary>
    public const string TestNotFound = "config.test.notfound";

    /// <summary>"Connect" section header.</summary>
    public const string ConnectHeader = "connect.header";

    /// <summary>Connect success message.</summary>
    public const string ConnectSuccess = "connect.success";

    /// <summary>Connect failure message (arg: reason).</summary>
    public const string ConnectFailed = "connect.failed";

    /// <summary>Connect: the code has been asked for and is not there yet.</summary>
    public const string ConnectStarting = "connect.starting";

    /// <summary>Pasted-key field label.</summary>
    public const string PasteKeyLabel = "connect.pastekey.label";

    /// <summary>Pasted-key field hint.</summary>
    public const string PasteKeyHint = "connect.pastekey.hint";

    /// <summary>"Use pasted key" button.</summary>
    public const string PasteKeyButton = "connect.pastekey.button";

    /// <summary>Auto-push toggle.</summary>
    public const string AutoPush = "config.autopush";

    /// <summary>Auto-push hint (arg: interval minutes).</summary>
    public const string AutoPushHint = "config.autopush.hint";

    /// <summary>Push-on-login toggle.</summary>
    public const string PushOnLogin = "config.pushonlogin";

    /// <summary>Says that the login toggle covers everything switched on below it, not just gear.</summary>
    public const string PushOnLoginHint = "config.pushonlogin.hint";

    /// <summary>Master opt-in toggle (R36).</summary>
    public const string EnablePushMaster = "config.enable.master";

    /// <summary>Master opt-in hint.</summary>
    public const string EnablePushMasterHint = "config.enable.master.hint";

    /// <summary>Shown by a page that lives from the account while the main switch is off.</summary>
    public const string MainSwitchOffHint = "config.enable.master.off";

    /// <summary>"Pushing…" status.</summary>
    public const string PushStarted = "push.started";

    /// <summary>Push success (arg: gearset count).</summary>
    public const string PushSuccess = "push.success";

    /// <summary>The singular of <see cref="PushSuccess"/>.</summary>
    public const string PushSuccessOne = "push.success.one";

    /// <summary>Last result in the menu: nothing changed since the last push.</summary>
    public const string PushSkippedUnchanged = "push.skipped.unchanged";

    /// <summary>Last result in the menu: an automatic push waits a moment.</summary>
    public const string PushSkippedThrottled = "push.skipped.throttled";

    /// <summary>Last result in the menu: the server asked for a pause.</summary>
    public const string PushSkippedBackoff = "push.skipped.backoff";

    /// <summary>Last result in the menu: held back while the reconciliation is open.</summary>
    public const string PushSkippedReviewOpen = "push.skipped.reviewopen";

    /// <summary>"Not connected" push message.</summary>
    public const string PushNotConnected = "push.notconnected";

    /// <summary>"Not logged in" push message.</summary>
    public const string PushNotLoggedIn = "push.notloggedin";

    /// <summary>"Failed local validation" push message.</summary>
    public const string PushInvalid = "push.invalid";

    /// <summary>"Nothing to push" message.</summary>
    public const string PushNothing = "push.nothing";

    /// <summary>401 error message.</summary>
    public const string Error401 = "error.401";

    /// <summary>403 error message.</summary>
    public const string Error403 = "error.403";

    /// <summary>409 error message.</summary>
    public const string Error409 = "error.409";

    /// <summary>422 error message.</summary>
    public const string Error422 = "error.422";

    /// <summary>400 error message.</summary>
    public const string Error400 = "error.400";

    /// <summary>429 error message.</summary>
    public const string Error429 = "error.429";

    /// <summary>Network error message.</summary>
    public const string ErrorNetwork = "error.network";

    /// <summary>Generic unexpected error message.</summary>
    public const string ErrorUnexpected = "error.unexpected";

    // Status window
    /// <summary>"Last push" label.</summary>
    public const string StatusLastPush = "status.lastpush";

    /// <summary>"Never" value.</summary>
    public const string StatusNever = "status.never";

    /// <summary>Overview: a sync that never went through, on its own after the sync's button.</summary>
    public const string StatusNeverAlone = "status.never.alone";

    /// <summary>Last result label.</summary>
    public const string StatusLastResult = "status.lastresult";

    /// <summary>Rate-limited until label (arg: seconds).</summary>
    public const string StatusRateLimited = "status.ratelimited";

    /// <summary>
    /// Warning that two or more gearsets share a job and a name, so the mapping between them is a guess
    /// (arg: count). Shown because the comparison may then sit on the wrong set, and because naming them
    /// apart is something only the player can do.
    /// </summary>
    public const string StatusGearsetIdentityAmbiguous = "status.identity.ambiguous";

    /// <summary>The singular of <see cref="StatusGearsetIdentityAmbiguous"/>.</summary>
    public const string StatusGearsetIdentityAmbiguousOne = "status.identity.ambiguous.one";

    /// <summary>
    /// Warning that gearsets were recognised by their position alone (arg: count), because neither the
    /// name nor the gear matched a stored set. Deliberately separate from
    /// <see cref="StatusGearsetIdentityAmbiguous"/>: renaming does not help here, and the advice that
    /// does help is to check the pinned target before the next sync settles the mapping.
    /// </summary>
    public const string StatusGearsetIdentityPositional = "status.identity.positional";

    /// <summary>The singular of <see cref="StatusGearsetIdentityPositional"/>.</summary>
    public const string StatusGearsetIdentityPositionalOne = "status.identity.positional.one";

    /// <summary>
    /// One live gearset this side would not attribute, so its comparison stays empty. Measured locally,
    /// unlike the two above, which repeat what the server said about its own matching: the server has
    /// distinct rows and reports no doubt at all, so without this the blindness is invisible and the empty
    /// comparison reads as a fault.
    /// </summary>
    /// <remarks>
    /// Three causes end up here and the text may not name only one. Two sets share a job and a name and
    /// nothing separates them; two live sets claim one identity, which is what a copy looks like until the
    /// next transfer; or the last answer disagreed with what was remembered. The first is ended by a
    /// different name and the other two by the next transfer, so the wording leads with the transfer and
    /// keeps the rename as what to try when it persists. It used to name the first cause alone and
    /// prescribe a rename, which for a freshly copied set is advice that fixes nothing.
    /// </remarks>
    public const string StatusGearsetUnattributedOne = "status.gearset.unattributed.one";

    /// <summary>The same for several (arg: count).</summary>
    public const string StatusGearsetUnattributedMany = "status.gearset.unattributed.many";

    /// <summary>
    /// Beside a gearset in the BiS window that has a target but could not be matched to it, because
    /// another gearset shares its job and its name. Told apart from "nothing pinned" on purpose: the
    /// remedy is a different name, and sending somebody to pin a target they already have is worse than
    /// saying nothing.
    /// </summary>
    public const string BisUnattributed = "bis.twin";

    /// <summary>"Push now" button.</summary>
    public const string PushNow = "status.pushnow";

    /// <summary>"Open settings" button.</summary>
    public const string OpenSettings = "status.opensettings";

    /// <summary>"Open web app" button.</summary>
    public const string OpenWebApp = "common.openwebapp";

    // Preview
    /// <summary>"Preview what will be sent" button.</summary>
    public const string PreviewButton = "preview.button";

    /// <summary>Preview header (arg: count).</summary>
    public const string PreviewHeader = "preview.header";

    /// <summary>The singular of <see cref="PreviewHeader"/>.</summary>
    public const string PreviewHeaderOne = "preview.header.one";

    /// <summary>One item in a previewed gearset.</summary>
    public const string PreviewItemsOne = "preview.items.one";

    /// <summary>{0} items in a previewed gearset.</summary>
    public const string PreviewItemsMany = "preview.items.many";

    /// <summary>Preview empty/none message.</summary>
    public const string PreviewEmpty = "preview.empty";

    // Scope check (R17)
    /// <summary>Warning that the key lacks gear:write.</summary>
    public const string ScopeMissing = "connect.scope.missing";

    // New push options
    /// <summary>Push-on-gearset-change toggle.</summary>
    public const string PushOnChange = "config.pushonchange";

    /// <summary>Push-on-gearset-change hint.</summary>
    public const string PushOnChangeHint = "config.pushonchange.hint";

    /// <summary>Toast toggle.</summary>
    public const string UseToasts = "config.toasts";

    /// <summary>Log verbosity label.</summary>
    public const string Verbosity = "config.verbosity";

    /// <summary>Log detail: only what matters.</summary>
    public const string VerbosityQuiet = "config.verbosity.quiet";

    /// <summary>Log detail: the usual.</summary>
    public const string VerbosityNormal = "config.verbosity.normal";

    /// <summary>Log detail: everything, for finding a fault.</summary>
    public const string VerbosityVerbose = "config.verbosity.verbose";

    /// <summary>Web app URL label.</summary>
    public const string WebAppUrlLabel = "config.webappurl.label";

    /// <summary>Web app URL hint.</summary>
    public const string WebAppUrlHint = "config.webappurl.hint";

    /// <summary>The button that puts every setting back to its default.</summary>
    public const string SettingsRestore = "config.restore";

    /// <summary>What it does, under the button.</summary>
    public const string SettingsRestoreHint = "config.restore.hint";

    /// <summary>Shown after the reset.</summary>
    public const string SettingsRestored = "config.restore.done";

    // Per-character opt-in
    /// <summary>Characters section header.</summary>
    public const string CharactersHeader = "config.characters.header";

    /// <summary>Characters section hint.</summary>
    public const string CharactersHint = "config.characters.hint";

    /// <summary>No characters recorded yet.</summary>
    public const string CharactersNone = "config.characters.none";

    /// <summary>Message when the current character is opted out.</summary>
    public const string CharacterDisabled = "push.characterdisabled";

    // BiS comparison (Feature A)
    /// <summary>"Compare with BiS" / refresh button.</summary>
    public const string BisRefresh = "bis.refresh";

    /// <summary>"Open BiS comparison" button (status window).</summary>
    public const string BisOpen = "status.openbis";

    /// <summary>Loading status.</summary>
    public const string BisLoading = "bis.loading";

    /// <summary>Message when the key lacks gear:read (reconnect needed).</summary>
    public const string BisReconnect = "bis.reconnect";

    /// <summary>Message when no BiS target exists yet.</summary>
    public const string BisNone = "bis.none";

    /// <summary>Per-gearset "complete" marker.</summary>
    public const string BisComplete = "bis.complete";

    /// <summary>Per-gearset match summary (args: matched, total).</summary>
    public const string BisSummary = "bis.summary";

    /// <summary>BiS hover-overlay header.</summary>
    public const string BisTooltipHeader = "bis.tooltip.header";

    /// <summary>BiS hover-overlay toggle.</summary>
    public const string BisTooltipToggle = "config.bistooltip";

    /// <summary>Settings: where the BiS information is shown.</summary>
    public const string BisPlacement = "config.bisplacement";

    /// <summary>BiS placement: the plugin's own window.</summary>
    public const string BisPlacementOverlay = "config.bisplacement.overlay";

    /// <summary>BiS placement: inside the game's tooltip.</summary>
    public const string BisPlacementTooltip = "config.bisplacement.tooltip";

    /// <summary>BiS placement: both.</summary>
    public const string BisPlacementBoth = "config.bisplacement.both";

    /// <summary>Settings: what each placement shows.</summary>
    public const string BisPlacementHint = "config.bisplacement.hint";

    /// <summary>Config: show "how to get it" sourcing on BiS pieces.</summary>
    public const string BisShowSourcing = "config.bissourcing";

    /// <summary>Config: sourcing toggle hint.</summary>
    public const string BisShowSourcingHint = "config.bissourcing.hint";

    /// <summary>"you have {0}" line (current item name).</summary>
    public const string BisYouHave = "bis.youhave";

    /// <summary>"in your inventory/armoury" line.</summary>
    public const string BisOwned = "bis.owned";

    /// <summary>"not owned" line.</summary>
    public const string BisNotOwned = "bis.notowned";

    /// <summary>"Materia: {0}" line (target materia names).</summary>
    public const string BisMateriaList = "bis.materialist";

    /// <summary>"Wrong: {0}" line — equipped materia that should be removed.</summary>
    public const string BisMateriaWrong = "bis.materiawrong";

    /// <summary>"Missing: {0}" line — target materia that should be socketed.</summary>
    public const string BisMateriaMissing = "bis.materiamissing";

    /// <summary>The marker after a target piece the set wants in HQ.</summary>
    public const string BisHq = "bis.hq";

    /// <summary>The right piece worn in NQ where the target wants HQ (the web's wording).</summary>
    public const string BisHqMissing = "bis.hqmissing";

    /// <summary>Crafter and gatherer set level 3.</summary>
    public const string BisCraftLevelHigh = "bis.craft.level.high";

    /// <summary>Crafter and gatherer set level 2.</summary>
    public const string BisCraftLevelMid = "bis.craft.level.mid";

    /// <summary>Crafter and gatherer set level 1.</summary>
    public const string BisCraftLevelBudget = "bis.craft.level.budget";

    /// <summary>The set's name for a set with newer pieces from the game (args: level, source, patch).</summary>
    public const string BisCraftNewer = "bis.craft.newer";

    /// <summary>The source of a set put together from the game data alone.</summary>
    public const string BisCraftSourceGame = "bis.craft.sourcegame";

    /// <summary>Which slots carry newer pieces from the game (args: the set it is based on, the slots).</summary>
    public const string BisCraftBasedOn = "bis.craft.basedon";

    /// <summary>The link to the set's own page at its source.</summary>
    public const string BisCraftOpenSet = "bis.craft.openset";

    /// <summary>Before the source link of a crafter or gatherer set.</summary>
    public const string BisCraftSource = "bis.craft.source";

    /// <summary>The target's computed stats (arg: the stats, joined).</summary>
    public const string BisCraftTotals = "bis.craft.totals";

    /// <summary>Under the totals: they leave out food and potions.</summary>
    public const string BisCraftNoFood = "bis.craft.nofood";

    /// <summary>A guaranteed materia slot in the meld plan (arg: its number).</summary>
    public const string BisMeldSlot = "bis.meld.slot";

    /// <summary>An overmeld slot in the meld plan (arg: its number).</summary>
    public const string BisMeldOver = "bis.meld.over";

    /// <summary>What sits in an unfilled slot when nothing does.</summary>
    public const string BisMeldEmpty = "bis.meld.empty";

    /// <summary>Hover on an unfilled slot (args: what is in it, what belongs there).</summary>
    public const string BisMeldDiffTip = "bis.meld.difftip";

    /// <summary>Hover on a slot filled by another materia that does the job (args: what is in it, what was asked for).</summary>
    public const string BisMeldEnoughTip = "bis.meld.enoughtip";

    /// <summary>Above the meld plan when the target piece is not worn yet.</summary>
    public const string BisMeldPlan = "bis.meld.plan";

    /// <summary>Hint when the current gearset has no BiS target (arg: gearset index).</summary>
    public const string BisNoTarget = "bis.notarget";

    /// <summary>BiS window: "current set" scope.</summary>
    public const string BisScopeCurrent = "bis.scope.current";

    /// <summary>BiS window: "all sets" scope.</summary>
    public const string BisScopeAll = "bis.scope.all";

    /// <summary>BiS window: filter label.</summary>
    public const string BisFilterLabel = "bis.filter";

    /// <summary>BiS page: label of the filter bar's block with the set switch and the refresh.</summary>
    public const string BisScopeLabel = "bis.scope.label";

    /// <summary>BiS page: label of the filter bar's block with the view switch.</summary>
    public const string BisViewLabel = "bis.view.label";

    /// <summary>BiS window filter: all slots.</summary>
    public const string BisFilterAll = "bis.filter.all";

    /// <summary>BiS window filter: incomplete only.</summary>
    public const string BisFilterIncomplete = "bis.filter.incomplete";

    /// <summary>BiS window filter: materia issues only.</summary>
    public const string BisFilterMateria = "bis.filter.materia";

    /// <summary>BiS window: nothing matches the current filter.</summary>
    public const string BisNothingShown = "bis.nothingshown";

    /// <summary>BiS window: header of the battle-class group.</summary>
    public const string BisRoleCombat = "bis.role.combat";

    /// <summary>BiS window: header of the Disciples of the Hand group.</summary>
    public const string BisRoleHand = "bis.role.hand";

    /// <summary>BiS window: header of the Disciples of the Land group.</summary>
    public const string BisRoleLand = "bis.role.land";

    /// <summary>
    /// BiS window: a job the catalogue has no list for at all (hand, land, a base class). Different from
    /// <see cref="BisNoTarget"/>, which means nothing is pinned yet and is the reader to act on; this one
    /// is not a fault and nobody can fix it. Shown rather than omitted, because a set that vanishes from
    /// the list gets reported as a bug, and this one is synced perfectly well.
    /// </summary>
    public const string BisNoCatalogue = "bis.nocatalogue";

    /// <summary>
    /// BiS window: this comparison target is provisional, because the server is still waiting to be told
    /// which stored set this gearset is.
    /// </summary>
    public const string BisProvisional = "bis.provisional";

    /// <summary>Reconciliation window title.</summary>
    public const string ReviewTitle = "review.title";

    /// <summary>Nothing is waiting — the normal state for almost everybody.</summary>
    public const string ReviewNothing = "review.nothing";

    /// <summary>This server has no reconciliation yet, which is an answer rather than a fault.</summary>
    public const string ReviewUnavailable = "review.unavailable";

    /// <summary>Re-read the questions.</summary>
    public const string ReviewRefresh = "review.refresh";

    /// <summary>
    /// Why the cards went away: the character on screen is not the one they were read for. Its own
    /// sentence rather than the label off the re-read button, which is what used to be shown here and
    /// left somebody staring at the word "re-read" in an otherwise empty window.
    /// </summary>
    public const string ReviewCharacterChanged = "review.characterchanged";

    /// <summary>
    /// Questions and inventory rows together, for the one line in the status panel and the review page's
    /// header. That row has no room to name both kinds, and the sum is what it is actually saying: this
    /// much is waiting.
    /// </summary>
    public const string ReviewDecisionsOne = "review.decisions.one";

    /// <summary>The same for none or several (arg: count).</summary>
    public const string ReviewDecisionsMany = "review.decisions.many";

    /// <summary>Answer: it is a new set, not any of these.</summary>
    public const string ReviewItIsNew = "review.itisnew";

    /// <summary>Answer: this candidate is the one.</summary>
    public const string ReviewThisIsIt = "review.thisisit";

    /// <summary>Per-candidate: do not offer this row again.</summary>
    public const string ReviewStopAsking = "review.stopasking";

    /// <summary>The verb that hands a row back: the plugin stops governing it.</summary>
    public const string ReviewTakeOut = "review.takeout";

    /// <summary>
    /// What releasing the row behind a question leaves the player with. The contract asks for this sentence
    /// by name, because a set that is plainly still in the game makes the verb read as impossible.
    /// </summary>
    public const string ReviewReleaseHeld = "review.release.held";

    /// <summary>The same, on a row the game no longer reports, where there is no live set to speak of.</summary>
    public const string ReviewReleaseOrphan = "review.release.orphan";

    /// <summary>Warning on a link onto a hand-made row, which is a one-way door.</summary>
    public const string ReviewAdoption = "review.adoption";

    /// <summary>What stays behind on a candidate that is being answered away (arg: name).</summary>
    public const string ReviewKeepsPin = "review.keepspin";

    /// <summary>
    /// What the other people keep seeing, where one team follows the row (args: the team, the set).
    /// The word "team" is in the sentence rather than left to the name: a team can be called anything,
    /// and a bare name at the start of a line reads as a word rather than as somebody else.
    /// </summary>
    public const string ReviewKeepsShareOne = "review.keepsshare.one";

    /// <summary>The same where several do (args: the teams, the set).</summary>
    public const string ReviewKeepsShareMany = "review.keepsshare.many";

    /// <summary>Heading over the written-out mapping.</summary>
    public const string ReviewBulkHeader = "review.bulk.header";

    /// <summary>Why some pairings are listed but cannot be applied by the shortcut.</summary>
    public const string ReviewBulkUnbacked = "review.bulk.unbacked";

    /// <summary>The same, where the listed rows are out for more than one reason.</summary>
    public const string ReviewBulkNotApplicable = "review.bulk.notapplicable";

    /// <summary>Note that a pairing had alternatives (arg: how many candidates).</summary>
    public const string ReviewBulkChoices = "review.bulk.choices";

    /// <summary>Column heading: this half is what the game reports.</summary>
    public const string ReviewBulkFromGame = "review.bulk.fromgame";

    /// <summary>Column heading: this half is what the server has stored.</summary>
    public const string ReviewBulkOnServer = "review.bulk.onserver";

    /// <summary>The set as the game lists it (args: its number in game, job, name).</summary>
    public const string ReviewBulkGameSet = "review.bulk.gameset";

    /// <summary>Joins the two halves in the confirmation, where there are no columns to align.</summary>
    public const string ReviewBulkBecomes = "review.bulk.becomes";

    /// <summary>The stored row it would be written onto (arg: its name).</summary>
    public const string ReviewBulkServerRow = "review.bulk.serverrow";

    /// <summary>It becomes a row of its own instead.</summary>
    public const string ReviewBulkServerNew = "review.bulk.servernew";

    /// <summary>Every pairing was struck out, so there is nothing left to apply.</summary>
    public const string ReviewBulkNothingLeft = "review.bulk.nothingleft";

    /// <summary>What the bulk button does, on the button.</summary>
    public const string ReviewBulkMeans = "review.bulk.means";

    /// <summary>Accept the whole mapping (arg: count).</summary>
    public const string ReviewAcceptAll = "review.acceptall";

    /// <summary>
    /// The warning over a bulk accept that would overwrite hand-made rows, where exactly one would be.
    /// Split from the plural because German has no honest form that fits both: "Bei 1 Zuordnungen" is
    /// wrong, and a count in a sentence is worth less than a sentence that reads.
    /// </summary>
    public const string ReviewAcceptAdoptionsOne = "review.acceptadoptions.one";

    /// <summary>The same warning for two or more (arg: count).</summary>
    public const string ReviewAcceptAdoptionsMany = "review.acceptadoptions.many";

    /// <summary>The last line of the confirmation's list when one pairing no longer fits on it.</summary>
    public const string ReviewBulkMoreOne = "review.bulk.more.one";

    /// <summary>The same for two or more (arg: count).</summary>
    public const string ReviewBulkMoreMany = "review.bulk.more.many";

    /// <summary>The state moved while the window was open.</summary>
    public const string ReviewStale = "review.stale";

    /// <summary>Too many decisions in the hour; how long the window is holding off (arg: seconds).</summary>
    public const string ReviewWaiting = "review.waiting";

    /// <summary>A delete was refused because the key lacks gear:delete; how to get it.</summary>
    public const string ReviewRefusedDelete = "review.refused.delete";

    /// <summary>A decision was refused because the key lacks some other scope.</summary>
    public const string ReviewRefusedReconnect = "review.refused.reconnect";

    /// <summary>A decision was refused because the player lacks a right in a team.</summary>
    public const string ReviewRefusedTeamRight = "review.refused.teamright";

    /// <summary>A decision was refused with a 403 that names no cause.</summary>
    public const string ReviewRefused = "review.refused";

    /// <summary>A decision failed for any other reason.</summary>
    public const string ReviewTryLater = "review.trylater";

    /// <summary>Under a locked delete button: the key lacks gear:delete, and how to get it.</summary>
    public const string ReviewDeleteLocked = "review.deletelocked";

    /// <summary>Header of the inventory half.</summary>
    public const string ReviewInventory = "review.inventory";

    /// <summary>Foldable group of rows already put aside, when there is one.</summary>
    public const string ReviewAsideGroupOne = "review.asidegroup.one";

    /// <summary>The same for several (arg: count).</summary>
    public const string ReviewAsideGroupMany = "review.asidegroup.many";

    /// <summary>When a push last reported a row (arg: timestamp).</summary>
    public const string ReviewLastSeen = "review.lastseen";

    /// <summary>A row no push ever reported, because it was made on the website.</summary>
    public const string ReviewMadeOnSite = "review.madeonsite";

    /// <summary>When a plugin row carries no last-reported date. Absence of a date is not a claim.</summary>
    public const string ReviewLastSeenUnknown = "review.lastseen.unknown";

    /// <summary>A row its owner hid on the website, which explains why it cannot be found there.</summary>
    public const string ReviewHiddenOnSite = "review.hiddenonsite";

    /// <summary>Where the carousel stands (args: position, total).</summary>
    public const string ReviewPosition = "review.position";

    /// <summary>The row goes and its pinned target with it (arg: the row name).</summary>
    public const string ReviewLosesPin = "review.losespin";

    /// <summary>A delete on a shared row is carried out as a release instead (arg: the row name).</summary>
    public const string ReviewDeleteBecomesRelease = "review.deletebecomesrelease";

    /// <summary>Card line: a BiS target is pinned to this row.</summary>
    public const string ReviewCardHasPin = "review.card.haspin";

    /// <summary>Card line: one team follows this row, so it cannot be deleted (arg: the team).</summary>
    public const string ReviewCardHasShareOne = "review.card.hasshare.one";

    /// <summary>The same where several do (arg: the teams).</summary>
    public const string ReviewCardHasShareMany = "review.card.hasshare.many";

    /// <summary>
    /// What the share means for the buttons, added to the line above only where a delete would otherwise
    /// be on offer. On a row already out of the plugin there is nothing to take out and nothing to delete,
    /// so the guidance would name two actions that are not there.
    /// </summary>
    public const string ReviewCardShareBlocksDelete = "review.card.shareblocksdelete";

    /// <summary>What delete does to a row that was not being reported anyway.</summary>
    public const string ReviewDeleteMeans = "review.delete.means";

    /// <summary>What putting a row aside does.</summary>
    public const string ReviewIgnoreMeans = "review.ignore.means";

    /// <summary>What taking a row back does.</summary>
    public const string ReviewReopenMeans = "review.reopen.means";

    /// <summary>A row the server sent without any gear.</summary>
    public const string ReviewNoItems = "review.noitems";

    /// <summary>Remove a row.</summary>
    public const string ReviewDelete = "review.delete";

    /// <summary>Undo a putting-aside.</summary>
    public const string ReviewReopen = "review.reopen";

    /// <summary>Put a row aside.</summary>
    public const string ReviewIgnore = "review.ignore";

    /// <summary>What deleting a row that still exists in game does.</summary>
    public const string ReviewDeleteComesBack = "review.deletecomesback";

    /// <summary>
    /// What a delete does, plainly. On a row with nothing hanging on it this is the only line there is,
    /// and it used to be missing: the confirmation warned about losing a pinned target the row did not
    /// have and said nothing about the row itself.
    /// </summary>
    public const string ReviewRowIsRemoved = "review.rowisremoved";

    /// <summary>
    /// What a release does, plainly: the row stays, stops being the plugin's, and stops following the
    /// game. The counterpart of <see cref="ReviewRowIsRemoved"/> and missing for the same reason.
    /// </summary>
    public const string ReviewLeavesGovernance = "review.leavesgovernance";

    /// <summary>Second click on an irreversible action: what it will do, and the way out.</summary>

    /// <summary>Opens the row on the website.</summary>
    public const string ReviewOpenOnSite = "review.openonsite";

    /// <summary>One further question that settled itself as a consequence.</summary>
    public const string ReviewAlsoSettledOne = "review.alsosettled.one";

    /// <summary>Several further questions that settled themselves (arg: count).</summary>
    public const string ReviewAlsoSettledMany = "review.alsosettled.many";

    /// <summary>Why a higher-scoring candidate is not the proposal (arg: the set it went to).</summary>
    public const string ReviewBlockedBy = "review.blockedby";

    /// <summary>A candidate stored under another job code than the set that arrived (arg: that code).</summary>
    public const string ReviewStoredAs = "review.storedas";

    /// <summary>What putting a candidate aside does, on the button that does it.</summary>
    public const string ReviewStopAskingMeans = "review.stopasking.means";

    /// <summary>The comparison in one line (args: name, percent, the non-zero counts already joined).</summary>
    public const string ReviewSimilarTo = "review.similar.to";

    /// <summary>One part of the comparison counts: slots that agree (arg: count). Only drawn when not zero.</summary>
    public const string ReviewCountSame = "review.count.same";

    /// <summary>One part of the comparison counts: same piece, other materia (arg: count). Only drawn when not zero.</summary>
    public const string ReviewCountMateria = "review.count.materia";

    /// <summary>One part of the comparison counts: another piece (arg: count). Only drawn when not zero.</summary>
    public const string ReviewCountOther = "review.count.other";

    /// <summary>The server own count for the pair, on hover (args: matched, total, percent).</summary>
    public const string ReviewSimilarServerCount = "review.similar.servercount";

    /// <summary>A weaker resemblance, named in one line rather than drawn (args: name, percent).</summary>
    public const string ReviewSimilarMore = "review.similar.more";

    /// <summary>
    /// The position the server last recorded for a set the live list cannot place (arg: the number).
    /// </summary>
    public const string ReviewSimilarLastAt = "review.similar.lastat";

    /// <summary>Label on the box that picks which stored row the comparison shows.</summary>
    public const string ReviewPickLabel = "review.pick.label";

    /// <summary>One entry in that box (args: name, percent).</summary>
    public const string ReviewPickOption = "review.pick.option";

    /// <summary>The entry the server proposes, marked as such (args: name, percent).</summary>
    public const string ReviewPickOptionProposed = "review.pick.option.proposed";

    /// <summary>Open the gear grid under an inventory comparison.</summary>
    public const string ReviewShowGear = "review.showgear";

    /// <summary>Fold it away again.</summary>
    public const string ReviewHideGear = "review.hidegear";

    /// <summary>What the grid is, for the reader deciding whether to open it.</summary>
    public const string ReviewShowGearMeans = "review.showgear.means";

    /// <summary>Where a released row came from (arg: when it was handed over).</summary>
    public const string ReviewReleasedOn = "review.releasedon";

    /// <summary>What taking a released row back does, which is more than reopening an ignore.</summary>
    public const string ReviewReopenUndoesRelease = "review.reopen.undoesrelease";

    /// <summary>Verdict: the row was handed to the website on purpose.</summary>
    public const string ReviewAdviceReleased = "review.advice.released";

    /// <summary>What to do with a released row, and what taking it back costs.</summary>
    public const string ReviewAdviceReleasedDo = "review.advice.released.do";

    /// <summary>What a link onto an ordinary parked row does (arg: its name).</summary>
    public const string ReviewLinkParked = "review.link.parked";

    /// <summary>What a link onto a released row costs: the frozen contents (arg: its name).</summary>
    public const string ReviewLinkReleased = "review.link.released";

    /// <summary>What a link onto a hand-made row costs (arg: its name).</summary>
    public const string ReviewLinkHandMade = "review.link.handmade";

    /// <summary>Verdict: the row was built on the website and was never in game.</summary>
    public const string ReviewAdviceHandMade = "review.advice.handmade";

    /// <summary>What to do with a hand-made row, which the server will not delete.</summary>
    public const string ReviewAdviceHandMadeDo = "review.advice.handmade.do";

    /// <summary>Verdict: nothing the player still has resembles this row.</summary>
    public const string ReviewAdviceUnique = "review.advice.unique";

    /// <summary>What to do when nothing resembles it.</summary>
    public const string ReviewAdviceUniqueDo = "review.advice.unique.do";

    /// <summary>Verdict: the row is a copy of one that is still there (arg: its name).</summary>
    public const string ReviewAdviceCopy = "review.advice.copy";

    /// <summary>What to do with a copy (arg: the other set's name).</summary>
    public const string ReviewAdviceCopyDo = "review.advice.copy.do";

    /// <summary>Verdict: the same pieces, other melds (arg: the other set's name).</summary>
    public const string ReviewAdviceMateria = "review.advice.materia";

    /// <summary>What to do when only the melds differ (arg: the other set's name).</summary>
    public const string ReviewAdviceMateriaDo = "review.advice.materia.do";

    /// <summary>Verdict: it resembles a set without being it (args: its name, differing slot count).</summary>
    public const string ReviewAdviceSimilar = "review.advice.similar";

    /// <summary>The same verdict where exactly one slot differs, so the sentence can be German (arg: its name).</summary>
    public const string ReviewAdviceSimilarOne = "review.advice.similarone";

    /// <summary>What to do when it merely resembles one.</summary>
    public const string ReviewAdviceSimilarDo = "review.advice.similar.do";

    /// <summary>
    /// What to do instead, on a row a team follows. Replaces whichever closing sentence the verdict would
    /// have given, because all of them name deleting and there is no delete on such a row.
    /// </summary>
    public const string ReviewAdviceUnshareFirst = "review.advice.unsharefirst";

    /// <summary>Which set stands on which side of the comparison (args: left set, right set, each as a sentence names it).</summary>
    public const string ReviewCompareSides = "review.compare.sides";

    /// <summary>Slot state: same item, same materia.</summary>
    public const string ReviewSlotSame = "review.slot.same";

    /// <summary>Slot state: same item, other materia. The one the numbers cannot say.</summary>
    public const string ReviewSlotMateria = "review.slot.materia";

    /// <summary>Slot state: a different item on the two sides.</summary>
    public const string ReviewSlotOther = "review.slot.other";

    /// <summary>Slot state: filled on the upper side only.</summary>
    public const string ReviewSlotOnlyHere = "review.slot.onlyhere";

    /// <summary>Slot state: filled on the lower side only.</summary>
    public const string ReviewSlotOnlyThere = "review.slot.onlythere";

    /// <summary>What the window is asking on a first sync after a website-first start (arg: count).</summary>
    public const string ReviewWebsiteFirst = "review.websitefirst";

    /// <summary>What answering "it is new" does, on the button that does it.</summary>
    public const string ReviewItIsNewMeans = "review.itisnew.means";

    /// <summary>What a question is, first line (arg: the name the set has in game).</summary>
    public const string ReviewQuestionWhat = "review.question.what";

    /// <summary>The server vouches for its suggestion (arg: the row it names).</summary>
    public const string ReviewQuestionSure = "review.question.sure";

    /// <summary>The server suggests without vouching (arg: the row it names).</summary>
    public const string ReviewQuestionUnsure = "review.question.unsure";

    /// <summary>The server proposes that the set really is new.</summary>
    public const string ReviewQuestionNew = "review.question.new";

    /// <summary>No proposal came with the question, so nothing is suggested.</summary>
    public const string ReviewQuestionNone = "review.question.none";

    /// <summary>
    /// The reader picked a candidate other than the proposed one (args: the pick, the proposal). The card
    /// used to keep naming the proposal while the comparison and the buttons had moved to the pick.
    /// </summary>
    public const string ReviewQuestionOwnPick = "review.question.ownpick";

    /// <summary>Leave this question out of the whole mapping, to answer on its own.</summary>
    public const string ReviewStrikeOut = "review.strikeout";

    /// <summary>Put a struck question back into the mapping.</summary>
    public const string ReviewPutBack = "review.putback";

    /// <summary>Confirm dialog heading for a delete, the one verb that cannot be undone.</summary>
    public const string ReviewConfirmDeleteTitle = "review.confirm.delete.title";

    /// <summary>Confirm dialog heading for taking a set out of the plugin.</summary>
    public const string ReviewConfirmReleaseTitle = "review.confirm.release.title";

    /// <summary>Confirm dialog heading for linking the set from the game onto a stored one.</summary>
    public const string ReviewConfirmLinkTitle = "review.confirm.link.title";

    /// <summary>Confirm dialog heading for the bulk accept.</summary>
    public const string ReviewConfirmBulkTitle = "review.confirm.bulk.title";

    /// <summary>Confirm dialog: which set it is about, first line of the text (arg: the set, quoted).</summary>
    public const string ReviewConfirmSet = "review.confirm.set";

    /// <summary>Confirm dialog button for a link.</summary>
    public const string ReviewConfirmLink = "review.confirm.link";

    /// <summary>Confirm dialog button for the bulk accept.</summary>
    public const string ReviewConfirmAccept = "review.confirm.accept";

    /// <summary>Question card: why the question exists, behind the "?" beside the set's name.</summary>
    public const string ReviewQuestionWhy = "review.question.why";

    /// <summary>"Copy name" context action.</summary>
    public const string BisCopyName = "bis.copyname";

    /// <summary>Hover hint for clickable items.</summary>
    public const string BisItemHint = "bis.itemhint";

    /// <summary>Server-info-bar click hint.</summary>
    public const string DtrClickHint = "dtr.clickhint";

    /// <summary>Toggle: show the server-info-bar entry.</summary>
    public const string ShowDtrBar = "config.dtrbar";

    /// <summary>Hint for the server-info-bar toggle.</summary>
    public const string ShowDtrBarHint = "config.dtrbar.hint";

    /// <summary>Gear vs BiS: the "shopping list" view (segment and empty-state title).</summary>
    public const string BisShoppingList = "bis.shopping";

    /// <summary>Shopping list: "materia to get" header.</summary>
    public const string BisShoppingMateria = "bis.shopping.materia";

    /// <summary>Shopping list: nothing left to get.</summary>
    public const string BisShoppingEmpty = "bis.shopping.empty";

    /// <summary>Gear vs BiS: the "grid" (character-screen layout) view segment.</summary>
    public const string BisGridView = "bis.grid";

    /// <summary>Gear vs BiS: the "slot list" view segment.</summary>
    public const string BisViewList = "bis.view.list";

    /// <summary>Gear vs BiS: what the three views show, behind the "?" after the view choice.</summary>
    public const string BisViewHelp = "bis.view.help";

    /// <summary>Gear vs BiS legend: the piece is the BiS piece and complete.</summary>
    public const string BisLegendOnBis = "bis.legend.onbis";

    /// <summary>Gear vs BiS legend: the right piece, its materia or high quality not yet.</summary>
    public const string BisLegendPartly = "bis.legend.partly";

    /// <summary>Gear vs BiS legend: another piece or an empty slot.</summary>
    public const string BisLegendWrong = "bis.legend.wrong";

    /// <summary>Gear vs BiS: what the refresh button does, on hover.</summary>
    public const string BisRefreshHint = "bis.refresh.hint";

    /// <summary>A have/need count on the Gear pages ("3 of 5"); {0} = have (capped at the need), {1} = need.</summary>
    public const string BisCountOf = "bis.count.of";

    /// <summary>A have-only count on the Gear pages ("3 owned"); {0} = count.</summary>
    public const string BisCountOwned = "bis.count.owned";

    /// <summary>A need-only count on the Gear pages ("3 needed"); {0} = count.</summary>
    public const string BisCountNeeded = "bis.count.needed";

    /// <summary>Gear vs BiS: a live set that cannot be matched with certainty, the short visible line.</summary>
    public const string BisUnattributedShort = "bis.twin.short";

    /// <summary>Gear vs BiS: a job without BiS lists, why the set is still fine, behind the "?".</summary>
    public const string BisNoCatalogueHint = "bis.nocatalogue.hint";

    /// <summary>Gear vs BiS needs: why the open slots have no known cost, behind the "?".</summary>
    public const string BisNeedsUnknownHint = "bis.needs.unknown.hint";

    // Owned items / inventory upload (Phase 2)
    /// <summary>Opt-in: also upload owned items (inventory).</summary>
    public const string SyncInventory = "config.syncinventory";

    /// <summary>Hint for the inventory opt-in.</summary>
    public const string SyncInventoryHint = "config.syncinventory.hint";

    /// <summary>The same hint in the consent dialog, which has no switches above it to point to.</summary>
    public const string ConsentInventoryHint = "consent.inventory.hint";

    /// <summary>Switch: send the currencies the server lists (on by default).</summary>
    public const string SyncCurrencies = "config.synccurrencies";

    /// <summary>Hint for the currencies switch: what is sent.</summary>
    public const string SyncCurrenciesHint = "config.synccurrencies.hint";

    /// <summary>Opt-in: also scan retainers when visited.</summary>
    public const string SyncRetainers = "config.syncretainers";

    /// <summary>Hint for the retainer opt-in.</summary>
    public const string SyncRetainersHint = "config.syncretainers.hint";

    /// <summary>"Sync inventory" button (status window).</summary>
    public const string InventorySyncButton = "inventory.sync.button";

    /// <summary>"Syncing inventory…" status.</summary>
    public const string InventoryStarted = "inventory.started";

    /// <summary>Inventory upload success (args: item count, scope count).</summary>
    public const string InventorySuccess = "inventory.success";

    /// <summary>The singular of <see cref="InventorySuccess"/>.</summary>
    public const string InventorySuccessOne = "inventory.success.one";

    /// <summary>403 error message specific to the inventory:write scope.</summary>
    public const string Error403Inventory = "error.403.inventory";

    // Weekly checklist (Phase 3)
    /// <summary>Opt-in: also sync the weekly checklist.</summary>
    public const string SyncWeekly = "config.syncweekly";

    /// <summary>Hint for the weekly-checklist opt-in.</summary>
    public const string SyncWeeklyHint = "config.syncweekly.hint";

    /// <summary>"Sync weekly" button (status window).</summary>
    public const string WeeklySyncButton = "weekly.sync.button";

    /// <summary>"Syncing weekly checklist…" status.</summary>
    public const string WeeklyStarted = "weekly.started";

    /// <summary>Weekly-checklist sync success (arg: merged field count).</summary>
    public const string WeeklySuccess = "weekly.success";

    /// <summary>The singular of <see cref="WeeklySuccess"/>.</summary>
    public const string WeeklySuccessOne = "weekly.success.one";

    /// <summary>403 error message specific to the characters:write scope.</summary>
    public const string Error403Weekly = "error.403.weekly";

    // Window layout: hub sections + config tabs
    /// <summary>Hub section header: sync actions.</summary>
    public const string SectionActions = "status.section.actions";

    /// <summary>
    /// Heading over the switches that decide <b>when</b> something is sent, as opposed to what.
    /// </summary>
    /// <remarks>
    /// This pair of headings is load-bearing rather than decorative. The two questions were confused
    /// until 2026-09-06, when the distinction was written into the hint texts; with those texts folded
    /// into tooltips, the headings are the only place it is still said out loud.
    /// </remarks>
    public const string SectionWhen = "config.section.when";

    /// <summary>Heading over the switches that decide <b>what</b> is sent.</summary>
    public const string SectionWhat = "config.section.what";

    /// <summary>Heading over what the plugin puts on the screen while playing.</summary>
    public const string SectionInGame = "config.section.ingame";

    /// <summary>Heading over the plugin's own settings: language, logging, the web address.</summary>
    public const string SectionPlugin = "config.section.plugin";

    /// <summary>Heading over how the team windows look.</summary>
    public const string SectionTeamsDisplay = "config.section.teamsdisplay";

    /// <summary>Heading over what the team windows start with each time they open.</summary>
    public const string SectionTeamsDefaults = "config.section.teamsdefaults";

    /// <summary>Heading over the two text-size sliders.</summary>
    public const string SectionTextSize = "config.section.textsize";

    /// <summary>Config tab: sync/upload options.</summary>
    public const string TabSync = "config.tab.sync";

    /// <summary>Config tab: display options.</summary>
    public const string TabDisplay = "config.tab.display";

    /// <summary>Config tab: per-character opt-in.</summary>
    public const string TabCharacters = "config.tab.characters";

    /// <summary>Config tab: connection management.</summary>
    public const string TabConnection = "config.tab.connection";

    // Log / diagnostics window
    /// <summary>"Open log" button.</summary>
    public const string OpenLog = "status.openlog";

    /// <summary>Empty-log placeholder.</summary>
    public const string LogEmpty = "log.empty";

    // Teams companion
    /// <summary>Teams window: enable/connect hint.</summary>
    public const string TeamsDisabledHint = "teams.disabledhint";

    /// <summary>Teams window: reconnect-for-scope hint.</summary>
    public const string TeamsScopeHint = "teams.scopehint";

    /// <summary>Teams status-window entry / window title.</summary>
    public const string TeamsOpen = "teams.open";

    /// <summary>Config: enable the Teams companion.</summary>
    public const string SyncTeams = "config.syncteams";

    /// <summary>Config: Teams companion hint.</summary>
    public const string SyncTeamsHint = "config.syncteams.hint";

    /// <summary>Tab: mit cheat sheet.</summary>
    public const string TeamsTabMit = "teams.tab.mit";

    /// <summary>Tab: content hub.</summary>
    public const string TeamsTabContent = "teams.tab.content";

    /// <summary>Tab: farm.</summary>
    public const string TeamsTabFarm = "teams.tab.farm";

    /// <summary>Tab: FFLogs.</summary>
    public const string TeamsTabLogs = "teams.tab.logs";

    /// <summary>Tab: absence.</summary>
    public const string TeamsTabAbsence = "teams.tab.absence";

    /// <summary>Team picker label.</summary>
    public const string TeamsTeamLabel = "teams.teamlabel";

    /// <summary>Loading placeholder.</summary>
    public const string TeamsLoading = "teams.loading";

    /// <summary>No teams placeholder.</summary>
    public const string TeamsNoTeams = "teams.noteams";

    // --- Phase E: line-up, open positions ----------------------------------------------------------

    /// <summary>Role name: tank.</summary>
    public const string TeamsRoleTank = "teams.role.tank";

    /// <summary>Role name: healer.</summary>
    public const string TeamsRoleHealer = "teams.role.healer";

    /// <summary>Role name: DPS.</summary>
    public const string TeamsRoleDps = "teams.role.dps";

    /// <summary>One tank (arg: 1).</summary>
    public const string TeamsRoleTankCountOne = "teams.role.tank.one";

    /// <summary>Several tanks (arg: count).</summary>
    public const string TeamsRoleTankCountMany = "teams.role.tank.many";

    /// <summary>One healer (arg: 1).</summary>
    public const string TeamsRoleHealerCountOne = "teams.role.healer.one";

    /// <summary>Several healers (arg: count).</summary>
    public const string TeamsRoleHealerCountMany = "teams.role.healer.many";

    /// <summary>One DPS (arg: 1).</summary>
    public const string TeamsRoleDpsCountOne = "teams.role.dps.one";

    /// <summary>Several DPS (arg: count).</summary>
    public const string TeamsRoleDpsCountMany = "teams.role.dps.many";

    /// <summary>Team picker entry with what is missing (args: team name, list).</summary>
    public const string TeamsLineupTeamMissing = "teams.lineup.teammissing";

    /// <summary>The line-up tab.</summary>
    public const string TeamsTabLineup = "teams.tab.lineup";

    /// <summary>Core characters against the target (args: count, target).</summary>
    public const string TeamsLineupCoreOfTarget = "teams.lineup.coreoftarget";

    /// <summary>Core characters where the team sets no target (arg: count).</summary>
    public const string TeamsLineupCoreNoTarget = "teams.lineup.corenotarget";

    /// <summary>Jobs of a role that no core character plays (arg: job list).</summary>
    public const string TeamsLineupNotPresent = "teams.lineup.notpresent";

    /// <summary>The positions a role's jobs hold (arg: list).</summary>
    public const string TeamsLineupPositions = "teams.lineup.positions";

    /// <summary>The jobs present in a role (arg: list).</summary>
    public const string TeamsLineupJobs = "teams.lineup.jobs";

    /// <summary>Label in front of a role's job icons.</summary>
    public const string TeamsLineupJobsLabel = "teams.lineup.jobs.label";

    /// <summary>Label in front of the icons of the jobs no core character plays.</summary>
    public const string TeamsLineupNotPresentLabel = "teams.lineup.notpresent.label";

    /// <summary>One member (arg: 1).</summary>
    public const string TeamsLineupMembersOne = "teams.lineup.members.one";

    /// <summary>Several members (arg: count).</summary>
    public const string TeamsLineupMembersMany = "teams.lineup.members.many";

    /// <summary>One core character (arg: 1).</summary>
    public const string TeamsLineupCoreCountOne = "teams.lineup.corecount.one";

    /// <summary>Several core characters (arg: count).</summary>
    public const string TeamsLineupCoreCountMany = "teams.lineup.corecount.many";

    /// <summary>One substitute (arg: 1).</summary>
    public const string TeamsLineupSubsOne = "teams.lineup.subs.one";

    /// <summary>Several substitutes (arg: count).</summary>
    public const string TeamsLineupSubsMany = "teams.lineup.subs.many";

    /// <summary>One character sharing no set (arg: 1).</summary>
    public const string TeamsLineupSharingNothingOne = "teams.lineup.sharingnothing.one";

    /// <summary>Several characters sharing no set (arg: count).</summary>
    public const string TeamsLineupSharingNothingMany = "teams.lineup.sharingnothing.many";

    /// <summary>One open join request (arg: 1).</summary>
    public const string TeamsLineupPendingOne = "teams.lineup.pending.one";

    /// <summary>Several open join requests (arg: count).</summary>
    public const string TeamsLineupPendingMany = "teams.lineup.pending.many";

    /// <summary>The limited jobs a team also takes (arg: list).</summary>
    public const string TeamsLineupAllows = "teams.lineup.allows";

    /// <summary>Job name: Blue Mage.</summary>
    public const string TeamsJobBlu = "teams.job.blu";

    /// <summary>Job name: Beastmaster.</summary>
    public const string TeamsJobBst = "teams.job.bst";

    /// <summary>Column: character.</summary>
    public const string TeamsLineupColName = "teams.lineup.col.name";

    /// <summary>Column: player.</summary>
    public const string TeamsLineupColMember = "teams.lineup.col.member";

    /// <summary>Column: position.</summary>
    public const string TeamsLineupColPosition = "teams.lineup.col.position";

    /// <summary>Column: jobs.</summary>
    public const string TeamsLineupColJobs = "teams.lineup.col.jobs";

    /// <summary>Column: status.</summary>
    public const string TeamsLineupColStatus = "teams.lineup.col.status";

    /// <summary>Status: core character.</summary>
    public const string TeamsLineupStatusCore = "teams.lineup.status.core";

    /// <summary>Status: substitute.</summary>
    public const string TeamsLineupStatusSub = "teams.lineup.status.sub";

    /// <summary>Status: paused.</summary>
    public const string TeamsLineupStatusPaused = "teams.lineup.status.paused";

    /// <summary>Status: blocked.</summary>
    public const string TeamsLineupStatusBlocked = "teams.lineup.status.blocked";

    /// <summary>Status: shares no set.</summary>
    public const string TeamsLineupStatusSharesNothing = "teams.lineup.status.sharesnothing";

    /// <summary>Marker for a placeholder instead of a real character.</summary>
    public const string TeamsLineupPlaceholder = "teams.lineup.placeholder";

    /// <summary>No characters in the team yet.</summary>
    public const string TeamsLineupNoCharacters = "teams.lineup.nocharacters";

    /// <summary>Title of the card with the next date that leaves a position open.</summary>
    public const string TeamsLineupNextOpenTitle = "teams.lineup.nextopen.title";

    /// <summary>The next date that leaves a position open (args: title, date, time).</summary>
    public const string TeamsLineupNextOpenWhen = "teams.lineup.nextopen.when";

    /// <summary>No date in the next 60 days leaves a position open.</summary>
    public const string TeamsLineupNoOpen = "teams.lineup.noopen";

    /// <summary>Button on a date: show who is in and who is missing.</summary>
    public const string TeamsCoverageToggle = "teams.coverage.toggle";

    /// <summary>Heading: open positions.</summary>
    public const string TeamsCoverageOpen = "teams.coverage.open";

    /// <summary>Heading: players who answered "maybe".</summary>
    public const string TeamsCoverageUnsure = "teams.coverage.unsure";

    /// <summary>Heading: positions a substitute covers.</summary>
    public const string TeamsCoverageCovered = "teams.coverage.covered";

    /// <summary>Heading: who could step in.</summary>
    public const string TeamsCoverageSuggestions = "teams.coverage.suggestions";

    /// <summary>Every position of the date is filled.</summary>
    public const string TeamsCoverageAllFilled = "teams.coverage.allfilled";

    /// <summary>Reason: declined.</summary>
    public const string TeamsCoverageReasonDeclined = "teams.coverage.reason.declined";

    /// <summary>Reason: absent.</summary>
    public const string TeamsCoverageReasonAbsent = "teams.coverage.reason.absent";

    /// <summary>Reason: away, for a caller who may not see the absence itself.</summary>
    public const string TeamsCoverageReasonAway = "teams.coverage.reason.away";

    /// <summary>Who covers a position (arg: substitute name).</summary>
    public const string TeamsCoverageBy = "teams.coverage.by";

    /// <summary>Marker for a suggestion that fits the role of an open position.</summary>
    public const string TeamsCoverageMatches = "teams.coverage.matches";

    /// <summary>Button: put in a substitute on the website.</summary>
    public const string TeamsCoverageSetSubstitute = "teams.coverage.setsubstitute";

    /// <summary>Button: create an invitation link. Shown only with the right to manage members.</summary>
    public const string TeamsInviteButton = "teams.invite.button";

    /// <summary>Hover of the invitation button: what the link does and that it is limited.</summary>
    public const string TeamsInviteButtonHint = "teams.invite.button.hint";

    /// <summary>Field: how many times the link may be used.</summary>
    public const string TeamsInviteUses = "teams.invite.uses";

    /// <summary>Field: how many days the link stays valid.</summary>
    public const string TeamsInviteDays = "teams.invite.days";

    /// <summary>Button: create it.</summary>
    public const string TeamsInviteCreate = "teams.invite.create";

    /// <summary>Button: close the invitation panel.</summary>
    public const string TeamsInviteClose = "teams.invite.close";

    /// <summary>Above a new link: shown once and stored nowhere.</summary>
    public const string TeamsInviteCreated = "teams.invite.created";

    /// <summary>Line in the player's own chat log after copying. It never carries the link.</summary>
    public const string TeamsInviteCopied = "teams.invite.copied";

    /// <summary>The user lacks the right to manage members in that team.</summary>
    public const string TeamsInviteNoRight = "teams.invite.noright";

    /// <summary>The key lacks a permission; reconnecting once helps.</summary>
    public const string TeamsInviteReconnect = "teams.invite.reconnect";

    /// <summary>Too many invitations, with no wait named.</summary>
    public const string TeamsInviteRateLimited = "teams.invite.ratelimited";

    /// <summary>Too many invitations; possible again in one minute (arg: 1).</summary>
    public const string TeamsInviteRateLimitedOne = "teams.invite.ratelimited.one";

    /// <summary>Too many invitations; possible again in several minutes (arg: minutes).</summary>
    public const string TeamsInviteRateLimitedMany = "teams.invite.ratelimited.many";

    /// <summary>The server refused the invitation and said why (arg: the server's own words).</summary>
    public const string TeamsInviteRejected = "teams.invite.rejected";

    /// <summary>Refresh button.</summary>
    public const string TeamsRefresh = "teams.refresh";

    /// <summary>Help button.</summary>
    public const string TeamsHelp = "teams.help";

    /// <summary>Working/saving placeholder.</summary>
    public const string TeamsWorking = "teams.working";

    /// <summary>Saved acknowledgement.</summary>
    public const string TeamsSaved = "teams.saved";

    /// <summary>No events placeholder.</summary>
    public const string TeamsNoEvents = "teams.noevents";

    /// <summary>Attendance counts format: yes {0}, maybe {1}, no {2}, total {3}.</summary>
    public const string TeamsAttendCounts = "teams.attendcounts";

    /// <summary>Compact answer count: yes (arg: count).</summary>
    public const string TeamsCountYes = "teams.count.yes";

    /// <summary>Compact answer count: maybe (arg: count).</summary>
    public const string TeamsCountMaybe = "teams.count.maybe";

    /// <summary>Compact answer count: no (arg: count).</summary>
    public const string TeamsCountNo = "teams.count.no";

    /// <summary>Compact answer count: not answered yet (arg: count).</summary>
    public const string TeamsCountOpen = "teams.count.open";

    /// <summary>RSVP yes.</summary>
    public const string TeamsRsvpYes = "teams.rsvp.yes";

    /// <summary>RSVP maybe.</summary>
    public const string TeamsRsvpMaybe = "teams.rsvp.maybe";

    /// <summary>RSVP no.</summary>
    public const string TeamsRsvpNo = "teams.rsvp.no";

    /// <summary>A past date: the badge before the player's answer.</summary>
    public const string TeamsPastBadge = "teams.past.badge";

    /// <summary>A past date: the player's answer ({0}).</summary>
    public const string TeamsYourAnswer = "teams.youranswer";

    /// <summary>A past date the player did not answer.</summary>
    public const string TeamsNoAnswer = "teams.noanswer";

    /// <summary>Plan picker label.</summary>
    public const string TeamsPlanLabel = "teams.planlabel";

    /// <summary>Job picker label.</summary>
    public const string TeamsJobLabel = "teams.joblabel";

    /// <summary>Show all jobs checkbox.</summary>
    public const string TeamsAllJobs = "teams.alljobs";

    /// <summary>The server has nothing for the chosen mit sheet.</summary>
    public const string TeamsNoPlan = "teams.noplan";

    /// <summary>Empty state: the team has no mit sheet at all.</summary>
    public const string TeamsNoPlanYet = "teams.noplan.yet";

    /// <summary>No placements placeholder.</summary>
    public const string TeamsNoPlacements = "teams.noplacements";

    /// <summary>Bosses header.</summary>
    public const string TeamsBosses = "teams.bosses";

    /// <summary>Resources header.</summary>
    public const string TeamsResources = "teams.resources";

    /// <summary>No content placeholder.</summary>
    public const string TeamsNoContent = "teams.nocontent";

    /// <summary>No farm data placeholder.</summary>
    public const string TeamsNoFarm = "teams.nofarm";

    /// <summary>Substitute (Ersatz) tag.</summary>
    public const string TeamsSubstitute = "teams.substitute";

    /// <summary>No BiS target placeholder.</summary>
    public const string TeamsTargetNone = "teams.targetnone";

    /// <summary>All BiS complete.</summary>
    public const string TeamsComplete = "teams.complete";

    /// <summary>Farm summary: one piece missing (arg: 1).</summary>
    public const string TeamsFarmMissingOne = "teams.farm.missing.one";

    /// <summary>Farm summary: several pieces missing (arg: count).</summary>
    public const string TeamsFarmMissingMany = "teams.farm.missing.many";

    /// <summary>Farm summary: one piece only to put on (arg: 1).</summary>
    public const string TeamsFarmEquipOne = "teams.farm.equip.one";

    /// <summary>Farm summary: several pieces only to put on (arg: count).</summary>
    public const string TeamsFarmEquipMany = "teams.farm.equip.many";

    /// <summary>Farm: the slots already on BiS, folded into one line (arg: slot list).</summary>
    public const string TeamsFarmOnBis = "teams.farm.onbis";

    /// <summary>Farm: a set's BiS bar, the target pieces worn (args: worn, target pieces).</summary>
    public const string TeamsFarmOnBisCount = "teams.farm.onbis.count";

    /// <summary>Farm legend: the cross of a piece still to get.</summary>
    public const string TeamsFarmLegendMissing = "teams.farm.legend.missing";

    /// <summary>Farm legend: the clock of a piece held but not worn.</summary>
    public const string TeamsFarmLegendEquip = "teams.farm.legend.equip";

    /// <summary>Farm legend: the tick of a piece on BiS.</summary>
    public const string TeamsFarmLegendOnBis = "teams.farm.legend.onbis";

    /// <summary>Farm view switch: by member.</summary>
    public const string TeamsFarmByMember = "teams.farm.bymember";

    /// <summary>Farm view switch: by boss.</summary>
    public const string TeamsFarmByBoss = "teams.farm.byboss";

    /// <summary>Farm by boss: nobody needs a drop.</summary>
    public const string TeamsFarmNoDrops = "teams.farm.nodrops";

    /// <summary>Farm by boss: the column of the piece.</summary>
    public const string TeamsFarmColPiece = "teams.farm.col.piece";

    /// <summary>Farm by boss: the column of who needs the piece.</summary>
    public const string TeamsFarmColNeededBy = "teams.farm.col.neededby";

    /// <summary>FFLogs not connected placeholder.</summary>
    public const string TeamsLogsNotConnected = "teams.logs.notconnected";

    /// <summary>No reports placeholder.</summary>
    public const string TeamsNoReports = "teams.noreports";

    /// <summary>One kill (FFLogs).</summary>
    public const string TeamsKillsOne = "teams.kills.one";

    /// <summary>{0} kills (FFLogs).</summary>
    public const string TeamsKillsMany = "teams.kills.many";

    /// <summary>One wipe (FFLogs).</summary>
    public const string TeamsWipesOne = "teams.wipes.one";

    /// <summary>{0} wipes (FFLogs).</summary>
    public const string TeamsWipesMany = "teams.wipes.many";

    /// <summary>Absence: from date.</summary>
    public const string TeamsAbsenceFrom = "teams.absence.from";

    /// <summary>Absence: to date.</summary>
    public const string TeamsAbsenceTo = "teams.absence.to";

    /// <summary>Absence: note.</summary>
    public const string TeamsAbsenceNote = "teams.absence.note";

    /// <summary>Absence: add button.</summary>
    public const string TeamsAbsenceAdd = "teams.absence.add";

    /// <summary>Absence: delete button.</summary>
    public const string TeamsAbsenceDelete = "teams.absence.delete";

    /// <summary>Absence: invalid date message.</summary>
    public const string TeamsAbsenceInvalid = "teams.absence.invalid";

    /// <summary>No absences placeholder.</summary>
    public const string TeamsNoAbsences = "teams.noabsences";

    /// <summary>Generic teams error.</summary>
    public const string TeamsErrorGeneric = "teams.error.generic";

    /// <summary>Forbidden (capability) error.</summary>
    public const string TeamsErrorForbidden = "teams.error.forbidden";

    /// <summary>Not a member (404) error.</summary>
    public const string TeamsNotMember = "teams.error.notmember";

    /// <summary>Network error.</summary>
    public const string TeamsErrorNetwork = "teams.error.network";

    /// <summary>Calendar hub entry / window.</summary>
    public const string TeamsCalendarOpen = "teams.calendar.open";

    /// <summary>Calendar: pick a day hint.</summary>
    public const string TeamsCalendarPickDay = "teams.calendar.pickday";

    /// <summary>Open the team in the web app.</summary>
    public const string TeamsOpenWeb = "teams.openweb";

    /// <summary>Mit sheet: phases label.</summary>
    public const string TeamsPhasesLabel = "teams.phases";

    /// <summary>Mit sheet: mechanic filter label.</summary>
    public const string TeamsFilterLabel = "teams.filter";

    /// <summary>Tag: raidwide.</summary>
    public const string TeamsTagRaidwide = "teams.tag.raidwide";

    /// <summary>Tag: tankbuster.</summary>
    public const string TeamsTagTankbuster = "teams.tag.tankbuster";

    /// <summary>Tag: other.</summary>
    public const string TeamsTagOther = "teams.tag.other";

    /// <summary>Cooldown tooltip: recast.</summary>
    public const string TeamsRecast = "teams.recast";

    /// <summary>Resource type: link.</summary>
    public const string TeamsResLink = "teams.res.link";

    /// <summary>Resource type: video.</summary>
    public const string TeamsResVideo = "teams.res.video";

    /// <summary>Resource type: plan.</summary>
    public const string TeamsResPlan = "teams.res.plan";

    /// <summary>Resource type: note.</summary>
    public const string TeamsResNote = "teams.res.note";

    /// <summary>Resource type: image.</summary>
    public const string TeamsResImage = "teams.res.image";

    /// <summary>Resource type: pdf.</summary>
    public const string TeamsResPdf = "teams.res.pdf";

    /// <summary>Resource type: file.</summary>
    public const string TeamsResFile = "teams.res.file";

    /// <summary>FFLogs: open this report.</summary>
    public const string TeamsFflogsReport = "teams.fflogs.report";

    /// <summary>FFLogs report table column: the date.</summary>
    public const string TeamsLogsColDate = "teams.fflogs.col.date";

    /// <summary>FFLogs report table column: the kills.</summary>
    public const string TeamsLogsColKills = "teams.fflogs.col.kills";

    /// <summary>FFLogs report table column: the wipes.</summary>
    public const string TeamsLogsColWipes = "teams.fflogs.col.wipes";

    /// <summary>FFLogs report table column: the fights.</summary>
    public const string TeamsLogsColFights = "teams.fflogs.col.fights";

    /// <summary>Config tab: teams.</summary>
    public const string TabTeams = "config.tab.teams";

    /// <summary>Display mode: icon + text.</summary>
    public const string TeamsDispIconText = "teams.disp.icontext";

    /// <summary>Display mode: icon only.</summary>
    public const string TeamsDispIcon = "teams.disp.icon";

    /// <summary>Display mode: text only.</summary>
    public const string TeamsDispText = "teams.disp.text";

    /// <summary>Config: resource label display.</summary>
    public const string TeamsResourceDisplayLabel = "teams.resdisplay";

    /// <summary>Config: resource label display hint.</summary>
    public const string TeamsResourceDisplayHint = "teams.resdisplay.hint";

    /// <summary>Config: show note bodies.</summary>
    public const string TeamsShowNotes = "teams.shownotes";

    /// <summary>Config: show note bodies hint.</summary>
    public const string TeamsShowNotesHint = "teams.shownotes.hint";

    /// <summary>Action tooltip: range.</summary>
    public const string TeamsRange = "teams.range";

    /// <summary>Action tooltip: radius.</summary>
    public const string TeamsRadius = "teams.radius";

    /// <summary>Action tooltip: cast.</summary>
    public const string TeamsCast = "teams.cast";

    /// <summary>Action tooltip: instant.</summary>
    public const string TeamsInstant = "teams.instant";

    /// <summary>Calendar legend: everyone present.</summary>
    public const string TeamsCalAllPresent = "teams.cal.allpresent";

    /// <summary>Calendar legend: unclear.</summary>
    public const string TeamsCalUnclear = "teams.cal.unclear";

    /// <summary>Calendar legend: someone missing.</summary>
    public const string TeamsCalMissing = "teams.cal.missing";

    /// <summary>Event kind: recurring.</summary>
    public const string TeamsRecurring = "teams.recurring";

    /// <summary>Event kind: single.</summary>
    public const string TeamsSingle = "teams.single";

    /// <summary>Tab: events (per-team list).</summary>
    public const string TeamsTabEvents = "teams.tab.events";

    /// <summary>Termine: show past occurrences ({0} = count).</summary>
    public const string TeamsShowPast = "teams.showpast";

    /// <summary>The singular of <see cref="TeamsShowPast"/>.</summary>
    public const string TeamsShowPastOne = "teams.showpast.one";

    /// <summary>Config: default job view.</summary>
    public const string TeamsDefaultJobLabel = "teams.defaultjob";

    /// <summary>Config: default = current job.</summary>
    public const string TeamsDefaultCurrentJob = "teams.defaultjob.current";

    /// <summary>Config: default = all jobs.</summary>
    public const string TeamsDefaultAllJobsOpt = "teams.defaultjob.all";

    /// <summary>Config: default show the "other" tag.</summary>
    public const string TeamsDefaultShowOther = "teams.defaultshowother";

    /// <summary>Config: default show-other hint.</summary>
    public const string TeamsDefaultShowOtherHint = "teams.defaultshowother.hint";

    /// <summary>Absence: new-entry heading.</summary>
    public const string TeamsAbsenceNew = "teams.absence.new";

    /// <summary>Absence: editing heading.</summary>
    public const string TeamsAbsenceEditing = "teams.absence.editing";

    /// <summary>Absence: update button.</summary>
    public const string TeamsAbsenceUpdate = "teams.absence.update";

    /// <summary>Absence: cancel edit.</summary>
    public const string TeamsAbsenceCancel = "teams.absence.cancel";

    /// <summary>Absence: the new entry was saved, the old one it replaces could not be removed.</summary>
    public const string TeamsAbsenceOldKept = "teams.absence.oldkept";

    /// <summary>Absence: current-list heading.</summary>
    public const string TeamsAbsenceCurrent = "teams.absence.current";

    /// <summary>Absence: edit button.</summary>
    public const string TeamsAbsenceEdit = "teams.absence.edit";

    /// <summary>Absence: end-before-start error.</summary>
    public const string TeamsAbsenceRangeInvalid = "teams.absence.rangeinvalid";

    /// <summary>Absence (server 1.5): the whole-day switch; off shows the two times.</summary>
    public const string TeamsAbsenceWholeDay = "teams.absence.wholeday";

    /// <summary>Absence (server 1.5): label of the level choice.</summary>
    public const string TeamsAbsenceLevel = "teams.absence.level";

    /// <summary>Absence level <c>x</c>: not there.</summary>
    public const string TeamsAbsenceLevelAway = "teams.absence.level.away";

    /// <summary>Absence level <c>2</c>: can.</summary>
    public const string TeamsAbsenceLevelCan = "teams.absence.level.can";

    /// <summary>Absence level <c>1</c>: if needed.</summary>
    public const string TeamsAbsenceLevelIfNeeded = "teams.absence.level.ifneeded";

    /// <summary>Absence: only "not there" takes a player out of events.</summary>
    public const string TeamsAbsenceLevelHint = "teams.absence.level.hint";

    /// <summary>Absence: a date outside yesterday to 400 days ahead.</summary>
    public const string TeamsAbsenceOutOfWindow = "teams.absence.outofwindow";

    /// <summary>Absence: only one time, or the same time twice.</summary>
    public const string TeamsAbsenceTimesInvalid = "teams.absence.timesinvalid";

    /// <summary>Absence list: an absence that holds for every team.</summary>
    public const string TeamsAbsenceAllTeams = "teams.absence.allteams";

    /// <summary>Absence list: an absence that holds for this team only.</summary>
    public const string TeamsAbsenceThisTeam = "teams.absence.thisteam";

    /// <summary>Absence form: what a new absence applies to (arg: team name).</summary>
    public const string TeamsAbsenceThisTeamOnly = "teams.absence.thisteamonly";

    /// <summary>Absence: help on absences for every team, which belong to the own times.</summary>
    public const string TeamsAbsenceScopeHint = "teams.absence.scopehint";

    /// <summary>Absence: asks before one is deleted (arg: the dates).</summary>
    public const string TeamsAbsenceDeleteAsk = "teams.absence.deleteask";

    /// <summary>Absence list column: the dates.</summary>
    public const string TeamsAbsenceColDates = "teams.absence.col.dates";

    /// <summary>Absence list column: the hours.</summary>
    public const string TeamsAbsenceColHours = "teams.absence.col.hours";

    /// <summary>Absence list column: the level.</summary>
    public const string TeamsAbsenceColLevel = "teams.absence.col.level";

    /// <summary>Absence list column: which teams it applies to.</summary>
    public const string TeamsAbsenceColFor = "teams.absence.col.for";

    /// <summary>Absence list: the end of the hours lies on the next day.</summary>
    public const string TeamsAbsenceNextDay = "teams.absence.nextday";

    /// <summary>Events tab: the player's own absence covers this date.</summary>
    public const string TeamsAwayHere = "teams.awayhere";

    /// <summary>Events tab: why the status reads "no" there, and where to delete the absence.</summary>
    public const string TeamsAwayHereHint = "teams.awayhere.hint";

    /// <summary>Teams: too many entries in a short time (429).</summary>
    public const string TeamsErrorRateLimited = "teams.error.ratelimited";

    /// <summary>Config: default phase selection.</summary>
    public const string TeamsDefaultPhasesLabel = "teams.defaultphases";

    /// <summary>Config: default = all phases.</summary>
    public const string TeamsDefaultPhasesAll = "teams.defaultphases.all";

    /// <summary>Config: default = first phase only.</summary>
    public const string TeamsDefaultPhasesFirst = "teams.defaultphases.first";

    /// <summary>Config: default phase hint.</summary>
    public const string TeamsDefaultPhasesHint = "teams.defaultphases.hint";

    /// <summary>Config: the mit sheet from top to bottom.</summary>
    public const string TeamsMitVertical = "teams.mit.vertical";

    /// <summary>Config: what the mit sheet from top to bottom looks like.</summary>
    public const string TeamsMitVerticalHint = "teams.mit.vertical.hint";

    /// <summary>Config: Termine text size.</summary>
    public const string TeamsEventScale = "teams.eventscale";

    /// <summary>Config: Termine text size hint.</summary>
    public const string TeamsEventScaleHint = "teams.eventscale.hint";

    /// <summary>Farm: unknown source placeholder.</summary>
    public const string TeamsFarmUnknownSource = "teams.farm.unknownsource";

    /// <summary>Farm route: no longer obtainable (retired).</summary>
    public const string TeamsFarmRetired = "teams.farm.retired";

    /// <summary>Farm route: market board.</summary>
    public const string TeamsFarmMarket = "teams.farm.market";

    /// <summary>Farm: coffer label (the chest a drop arrives as).</summary>
    public const string TeamsFarmCoffer = "teams.farm.coffer";

    /// <summary>Farm tooltip: heading for the full list of routes.</summary>
    public const string TeamsFarmWaysHeading = "teams.farm.ways";

    /// <summary>Farm tooltip: the piece you hand in (a slot, not a purchase).</summary>
    public const string TeamsFarmHandIn = "teams.farm.handin";

    /// <summary>Context menu: pin the vendor NPC on the in-game map.</summary>
    public const string TeamsFarmShowOnMap = "teams.farm.showonmap";

    /// <summary>Sourcing step: fight/earn it (a drop).</summary>
    public const string SourceStepFight = "source.step.fight";

    /// <summary>Sourcing step: buy it.</summary>
    public const string SourceStepBuy = "source.step.buy";

    /// <summary>Sourcing step: upgrade/augment it.</summary>
    public const string SourceStepAugment = "source.step.augment";

    /// <summary>Sourcing step: craft it.</summary>
    public const string SourceStepCraft = "source.step.craft";

    /// <summary>Sourcing step: get the base piece (fallback when the chain is unknown).</summary>
    public const string SourceStepBase = "source.step.base";

    /// <summary>Sourcing: no info available.</summary>
    public const string SourceNoInfo = "source.noinfo";

    /// <summary>Sourcing: the base piece is already owned (equipped), so only the upgrade remains.</summary>
    public const string SourceBaseOwned = "source.baseowned";

    /// <summary>Sourcing: the coffer this piece drops in is already in the bag.</summary>
    public const string SourceCofferOwned = "source.cofferowned";

    /// <summary>Sourcing: this way is doable right now with what you hold.</summary>
    public const string SourceDoableNow = "source.doablenow";

    /// <summary>Sourcing: separates alternative acquisition ways ("or").</summary>
    public const string SourceOr = "source.or";

    /// <summary>Menu/command: open the what's-new window.</summary>
    public const string WhatsNewOpen = "whatsnew.open";

    /// <summary>What's new: link to the full changelog.</summary>
    public const string WhatsNewFullChangelog = "whatsnew.fullchangelog";

    /// <summary>Config: auto-open the notes after an update.</summary>
    public const string WhatsNewOnUpdate = "whatsnew.onupdate";

    /// <summary>Config: auto-open hint.</summary>
    public const string WhatsNewOnUpdateHint = "whatsnew.onupdate.hint";

    // Purchase advisor ("Kaufberater"): the intermediate gear on the way to BiS.

    /// <summary>Menu/command: open the purchase-advisor window.</summary>
    public const string AdvisorOpen = "advisor.open";

    /// <summary>Advisor: what this window is for.</summary>
    public const string AdvisorIntro = "advisor.intro";

    /// <summary>Advisor: the gearset picker label.</summary>
    public const string AdvisorSetLabel = "advisor.setlabel";

    /// <summary>Advisor: this set carries no web identity, so no plan can be addressed.</summary>
    public const string AdvisorNoTarget = "advisor.plan.notarget";

    /// <summary>Advisor: no plan is saved for this set (a normal state).</summary>
    public const string AdvisorNoPlan = "advisor.plan.noplan";

    /// <summary>Advisor: the plugin has not learned this character's server id yet.</summary>
    public const string AdvisorNoCharacter = "advisor.plan.nocharacter";

    /// <summary>Advisor: when the shown plan was last saved.</summary>
    public const string AdvisorPlanSaved = "advisor.plan.saved";

    /// <summary>Advisor: the planned piece is already worn.</summary>
    public const string AdvisorPlanWorn = "advisor.plan.worn";

    /// <summary>Advisor: the planned piece is still missing.</summary>
    public const string AdvisorPlanMissing = "advisor.plan.missing";

    /// <summary>Advisor: view toggle — the server's recommendation.</summary>
    public const string AdvisorViewRecommendation = "advisor.view.recommendation";

    /// <summary>Advisor: view toggle — the player's own layout.</summary>
    public const string AdvisorViewPlan = "advisor.view.plan";

    /// <summary>Advisor: ranking label.</summary>
    public const string AdvisorSortLabel = "advisor.sort.label";

    /// <summary>Advisor: label of the filter bar's block with the view switch and the refresh.</summary>
    public const string AdvisorViewLabel = "advisor.view.label";

    /// <summary>Advisor ranking: biggest gain first.</summary>
    public const string AdvisorSortPower = "advisor.sort.power";

    /// <summary>Advisor ranking: best gain per tomestone.</summary>
    public const string AdvisorSortValue = "advisor.sort.value";

    /// <summary>Advisor ranking: cheapest first.</summary>
    public const string AdvisorSortCheap = "advisor.sort.cheap";

    /// <summary>Advisor: recompute the advice.</summary>
    public const string AdvisorRefresh = "advisor.refresh";

    /// <summary>Advisor step: buy it with tomestones.</summary>
    public const string AdvisorStepBuy = "advisor.step.buy";

    /// <summary>Advisor step: augment the base you wear.</summary>
    public const string AdvisorStepAugment = "advisor.step.augment";

    /// <summary>Advisor step: farm the Extreme-Trial piece.</summary>
    public const string AdvisorStepTrial = "advisor.step.trial";

    /// <summary>Advisor step: trade the raid books.</summary>
    public const string AdvisorStepBooks = "advisor.step.books";

    /// <summary>Advisor step: you own it already, just put it on.</summary>
    public const string AdvisorStepEquip = "advisor.step.equip";

    /// <summary>Advisor schedule: doable right now.</summary>
    public const string AdvisorWhenNow = "advisor.when.now";

    /// <summary>Advisor schedule: capped weeks still to save.</summary>
    public const string AdvisorWhenWeeks = "advisor.when.weeks";

    /// <summary>The singular of <see cref="AdvisorWhenWeeks"/>.</summary>
    public const string AdvisorWhenWeeksOne = "advisor.when.weeks.one";

    /// <summary>Advisor schedule: books still to collect.</summary>
    public const string AdvisorWhenBooks = "advisor.when.books";

    /// <summary>The advice failed to load and is asked for again after a pause.</summary>
    public const string AdvisorReadFailed = "advisor.readfailed";

    /// <summary>The singular of <see cref="AdvisorWhenBooks"/>.</summary>
    public const string AdvisorWhenBooksOne = "advisor.when.books.one";

    /// <summary>Advisor: the tomestone price of a step.</summary>
    public const string AdvisorCostTomes = "advisor.cost.tomes";

    /// <summary>Advisor: the vendor a purchase is made at.</summary>
    public const string AdvisorVendor = "advisor.vendor";

    /// <summary>Advisor: the piece this step eventually leads to.</summary>
    public const string AdvisorLeadsTo = "advisor.leadsto";

    /// <summary>Advisor: nothing deterministic left to do.</summary>
    public const string AdvisorNothingToDo = "advisor.nothingtodo";

    /// <summary>Advisor: slots are still open, but none of them is a step you can plan for.</summary>
    public const string AdvisorNoSteps = "advisor.nosteps";

    /// <summary>The singular of <see cref="AdvisorNoSteps"/>.</summary>
    public const string AdvisorNoStepsOne = "advisor.nosteps.one";

    /// <summary>Advisor: heading of the remaining material/book needs.</summary>
    public const string AdvisorNeeds = "advisor.needs";

    /// <summary>Advisor: save the edited layout.</summary>
    public const string AdvisorSave = "advisor.save";

    /// <summary>Advisor: fill the layout from the recommendation.</summary>
    public const string AdvisorAdopt = "advisor.adopt";

    /// <summary>Advisor: drop the saved layout and fall back to the recommendation.</summary>
    public const string AdvisorDeletePlan = "advisor.delete";

    /// <summary>Advisor: the save went through.</summary>
    public const string AdvisorSaved = "advisor.saved";

    /// <summary>Advisor: the save did not go through.</summary>
    public const string AdvisorSaveFailed = "advisor.savefailed";

    /// <summary>Advisor: this pick matches the recommendation.</summary>
    public const string AdvisorIsRecommended = "advisor.isrecommended";

    /// <summary>Advisor: this pick is the BiS piece itself.</summary>
    public const string AdvisorIsBis = "advisor.isbis";

    /// <summary>Advisor: computing the advice.</summary>
    public const string AdvisorLoadingOptions = "advisor.loadingoptions";

    /// <summary>Advisor: the layout has unsaved edits.</summary>
    public const string AdvisorUnsaved = "advisor.unsaved";

    /// <summary>Advisor: what the refresh button does, on hover.</summary>
    public const string AdvisorRefreshHint = "advisor.refresh.hint";

    /// <summary>Advisor summary: the tomestone balance row's key.</summary>
    public const string AdvisorTomes = "advisor.tomes";

    /// <summary>Advisor summary: the weekly cap row's key.</summary>
    public const string AdvisorWeeklyCap = "advisor.weeklycap";

    /// <summary>Advisor step: the server says "now", but a material it consumes is still missing.</summary>
    public const string AdvisorWhenMaterial = "advisor.when.material";

    /// <summary>Advisor: why there is no plan for a set without a web identity, behind the "?".</summary>
    public const string AdvisorNoTargetHint = "advisor.plan.notarget.hint";

    /// <summary>Advisor layout: how to make an own layout, behind the "?".</summary>
    public const string AdvisorNoPlanHint = "advisor.plan.noplan.hint";

    /// <summary>Advisor: why the open slots have no step, behind the "?".</summary>
    public const string AdvisorNoStepsHint = "advisor.nosteps.hint";

    /// <summary>Menu/command: open the report window.</summary>
    public const string ReportOpen = "report.open";

    /// <summary>Report: window title.</summary>
    public const string ReportWindowTitle = "report.title";

    /// <summary>Report: what this window is for.</summary>
    public const string ReportIntro = "report.intro";

    /// <summary>Report: the subject line label.</summary>
    public const string ReportSubject = "report.subject";

    /// <summary>Report: the message body label.</summary>
    public const string ReportMessage = "report.message";

    /// <summary>Report form: the text field for a suggestion.</summary>
    public const string ReportMessageFeature = "report.message.feature";

    /// <summary>Report form: the text field for feedback.</summary>
    public const string ReportMessageFeedback = "report.message.feedback";

    /// <summary>Report form: the text field for anything else.</summary>
    public const string ReportMessageOther = "report.message.other";

    /// <summary>Report: send it.</summary>
    public const string ReportSend = "report.send";

    /// <summary>Report: in flight.</summary>
    public const string ReportSending = "report.sending";

    /// <summary>Report: it arrived.</summary>
    public const string ReportSent = "report.sent";

    /// <summary>Report form: one more character needed.</summary>
    public const string ReportCharsLeftOne = "report.charsleft.one";

    /// <summary>Report form: {0} more characters needed.</summary>
    public const string ReportCharsLeftMany = "report.charsleft.many";

    /// <summary>Report window: the subject when a page failed to draw.</summary>
    public const string ReportPageFailedSubject = "report.pagefailed.subject";

    /// <summary>Report form: the subject is still empty.</summary>
    public const string ReportNeedSubject = "report.needsubject";

    /// <summary>Report form: what travels along, in short; the "?" lists it.</summary>
    public const string ReportContextShort = "report.context.short";

    /// <summary>Report form, sent-along list: the character.</summary>
    public const string ReportCtxCharacter = "report.ctx.character";

    /// <summary>Report form, sent-along list: the world.</summary>
    public const string ReportCtxWorld = "report.ctx.world";

    /// <summary>Report form, sent-along list: the plugin version.</summary>
    public const string ReportCtxPlugin = "report.ctx.plugin";

    /// <summary>Report form, sent-along list: the game version.</summary>
    public const string ReportCtxGame = "report.ctx.game";

    /// <summary>Report form, sent-along list: the Dalamud version.</summary>
    public const string ReportCtxDalamud = "report.ctx.dalamud";

    /// <summary>Report form, sent-along list: where the report was started.</summary>
    public const string ReportCtxWhere = "report.ctx.where";

    /// <summary>Report: no key at all.</summary>
    public const string ReportNotConnected = "report.notconnected";

    /// <summary>Report: the key does not carry the contact permission yet.</summary>
    public const string ReportNoScope = "report.noscope";

    /// <summary>Report: too many reports this hour.</summary>
    public const string ReportRateLimited = "report.ratelimited";

    /// <summary>Report: the server could not deliver it — nothing was stored.</summary>
    public const string ReportUndelivered = "report.undelivered";

    /// <summary>Report: anything else went wrong.</summary>
    public const string ReportFailed = "report.failed";

    /// <summary>Report: reminder that logs do not belong in the text.</summary>
    public const string ReportNoLogs = "report.nologs";

    /// <summary>Report: pick a topic so it lands in the right channel.</summary>
    public const string ReportTopic = "report.topic";

    /// <summary>Report topic: something is broken.</summary>
    public const string ReportKindBug = "report.kind.bug";

    /// <summary>Report topic: a wish or an improvement.</summary>
    public const string ReportKindFeature = "report.kind.feature";

    /// <summary>Report topic: praise, criticism, impressions.</summary>
    public const string ReportKindFeedback = "report.kind.feedback";

    /// <summary>Report topic: everything else, questions included.</summary>
    public const string ReportKindOther = "report.kind.other";

    /// <summary>Report: what the chosen topic is for.</summary>
    public const string ReportHintBug = "report.hint.bug";

    /// <summary>Report: what the chosen topic is for.</summary>
    public const string ReportHintFeature = "report.hint.feature";

    /// <summary>Report: what the chosen topic is for.</summary>
    public const string ReportHintFeedback = "report.hint.feedback";

    /// <summary>Report: what the chosen topic is for.</summary>
    public const string ReportHintOther = "report.hint.other";

    /// <summary>Report: the direct ways to get in touch instead.</summary>
    public const string ReportDirect = "report.direct";

    /// <summary>Report: open the Discord invite.</summary>
    public const string ReportDiscord = "report.discord";

    /// <summary>Connection: the plugin is pointed at a non-production address.</summary>
    public const string BaseUrlCustom = "config.baseurl.custom";

    /// <summary>Inventory: the saddlebag has to be opened once before it can be read.</summary>
    public const string InventorySaddlebagClosed = "inventory.saddlebagclosed";

    /// <summary>Farm: the piece is already in a bag, only waiting to be put on.</summary>
    public const string TeamsFarmJustEquip = "teams.farm.justequip";

    /// <summary>Farm: a member already has the piece — neutral wording, since it is not the player.</summary>
    public const string TeamsFarmAlreadyHas = "teams.farm.alreadyhas";

    /// <summary>Farm: the set's own requirement, for a member whose stock the plugin cannot see.</summary>
    public const string TeamsNeedsRequires = "teams.farm.requires";

    /// <summary>Farm: says plainly that a teammate's stock is not something the plugin knows.</summary>
    public const string TeamsStockUnknown = "teams.farm.stockunknown";

    /// <summary>BiS: accordion heading — what this set still needs in total.</summary>
    public const string BisNeedsHeading = "bis.needs.heading";

    /// <summary>BiS: the tomestones the remaining purchases add up to, against the balance.</summary>
    public const string BisNeedsTomes = "bis.needs.tomes";

    /// <summary>BiS: how many tomestones are still short.</summary>
    public const string BisNeedsShort = "bis.needs.short";

    /// <summary>The singular of <see cref="BisNeedsShort"/>.</summary>
    public const string BisNeedsShortOne = "bis.needs.short.one";

    /// <summary>BiS: roughly how many capped weeks that is.</summary>
    public const string BisNeedsWeeks = "bis.needs.weeks";

    /// <summary>The singular of <see cref="BisNeedsWeeks"/>.</summary>
    public const string BisNeedsWeeksOne = "bis.needs.weeks.one";

    /// <summary>BiS: the balance already covers the remaining purchases.</summary>
    public const string BisNeedsCovered = "bis.needs.covered";

    /// <summary>BiS: nothing left to buy or collect for this set.</summary>
    public const string BisNeedsNothing = "bis.needs.nothing";

    /// <summary>BiS: slots are still open, but nothing is known about what they cost.</summary>
    public const string BisNeedsUnknown = "bis.needs.unknown";

    /// <summary>The singular of <see cref="BisNeedsUnknown"/>.</summary>
    public const string BisNeedsUnknownOne = "bis.needs.unknown.one";

    /// <summary>Config: purchase-advisor text size.</summary>
    public const string AdvisorScale = "advisor.scale";

    /// <summary>Config: purchase-advisor text size hint.</summary>
    public const string AdvisorScaleHint = "advisor.scale.hint";

    /// <summary>Advisor: headline card — the single best next move.</summary>
    public const string AdvisorNextBest = "advisor.nextbest";

    /// <summary>Advisor: how much of the remaining way to BiS a step closes.</summary>
    public const string AdvisorProgress = "advisor.progress";

    /// <summary>Advisor: how many slots already sit on BiS.</summary>
    public const string AdvisorOnBis = "advisor.onbis";

    /// <summary>Advisor: average item level, current → target.</summary>
    public const string AdvisorAvgIlvl = "advisor.avgilvl";

    /// <summary>Advisor: heading of the per-slot grid.</summary>
    public const string AdvisorYourSet = "advisor.yourset";

    /// <summary>Advisor: heading of the ranked step list.</summary>
    public const string AdvisorOrderHeading = "advisor.order";

    /// <summary>Advisor legend: the filled square, a piece you own and only have to put on.</summary>
    public const string AdvisorLegendOwned = "advisor.legend.owned";

    /// <summary>Advisor legend: the clock, the next purchase.</summary>
    public const string AdvisorLegendNext = "advisor.legend.next";

    /// <summary>Advisor legend: the outlined diamond, nothing left that can be planned.</summary>
    public const string AdvisorLegendBest = "advisor.legend.best";

    /// <summary>Holdings: heading of the "where it sits" breakdown.</summary>
    public const string HoldingWhere = "holding.where";

    /// <summary>Storage: inventory bags.</summary>
    public const string HoldingBags = "holding.bags";

    /// <summary>Storage: chocobo saddlebag.</summary>
    public const string HoldingSaddlebag = "holding.saddlebag";

    /// <summary>Storage: armoury chest.</summary>
    public const string HoldingArmoury = "holding.armoury";

    /// <summary>Storage: currently worn.</summary>
    public const string HoldingEquipped = "holding.equipped";

    /// <summary>Storage: glamour dresser.</summary>
    public const string HoldingGlamour = "holding.glamour";

    /// <summary>Storage: armoire / cabinet.</summary>
    public const string HoldingArmoire = "holding.armoire";

    /// <summary>Storage: a retainer (unnamed).</summary>
    public const string HoldingRetainer = "holding.retainer";

    /// <summary>Storage: hand-marked on the website.</summary>
    public const string HoldingManual = "holding.manual";

    /// <summary>Advisor: heading of the stock section.</summary>
    public const string AdvisorStockHeading = "advisor.stock.heading";

    /// <summary>Advisor: where the stock numbers come from.</summary>
    public const string AdvisorStockHint = "advisor.stock.hint";

    /// <summary>Advisor: the server has not sent a stock list (yet).</summary>
    public const string AdvisorStockEmpty = "advisor.stock.empty";

    /// <summary>Advisor stock group: upgrade materials.</summary>
    public const string AdvisorStockMaterial = "advisor.stock.material";

    /// <summary>Advisor stock group: the universal upgrade stone.</summary>
    public const string AdvisorStockStone = "advisor.stock.stone";

    /// <summary>Advisor stock group: raid books / tokens.</summary>
    public const string AdvisorStockBook = "advisor.stock.book";

    /// <summary>Advisor: reading the plan.</summary>
    public const string AdvisorLoading = "advisor.loading";

    /// <summary>Advisor: the key lacks the plans:read scope.</summary>
    public const string AdvisorScopeHint = "advisor.scopehint";

    // Relics (server 1.5)
    /// <summary>Menu entry: open the relic view.</summary>
    public const string RelicOpen = "relic.open";

    /// <summary>Relic view: the combat part.</summary>
    public const string RelicCombat = "relic.combat";

    /// <summary>Relic view: the crafting and gathering part.</summary>
    public const string RelicCraft = "relic.craft";

    /// <summary>Relic view: the one-line reminder about the glamour dresser and the armoire.</summary>
    public const string RelicReminder = "relic.reminder";

    /// <summary>Relic view: the inventory sync is off or never ran for this character.</summary>
    public const string RelicInventoryOff = "relic.inventoryoff";

    /// <summary>Relic view: loading.</summary>
    public const string RelicLoading = "relic.loading";

    /// <summary>Relic view: the read failed.</summary>
    public const string RelicError = "relic.error";

    /// <summary>Relic view: the account has no character.</summary>
    public const string RelicNoCharacter = "relic.nocharacter";

    /// <summary>Relic view: the series count, one job ({0} done of {1}).</summary>
    public const string RelicSeriesCountOne = "relic.seriescount.one";

    /// <summary>Relic view: the series count, several jobs ({0} done of {1}).</summary>
    public const string RelicSeriesCountMany = "relic.seriescount.many";

    /// <summary>Relic view: the label before the next stage's name.</summary>
    public const string RelicNext = "relic.next";

    /// <summary>Relics: the folded line over the finished jobs of a group; the count shows beside it.</summary>
    public const string RelicFinished = "relic.finished";

    /// <summary>Relic view: tooltip of the next stage's name, which opens the job's row on the website.</summary>
    public const string RelicWebsite = "relic.website";

    /// <summary>Relic stage tooltip: held.</summary>
    public const string RelicStageHeld = "relic.stage.held";

    /// <summary>The heading of a stage's tooltip: {0} its number, {1} its name, {2} the item level.</summary>
    public const string RelicStageHeading = "relic.stage.heading";

    /// <summary>Relic stage tooltip: ticked by the player.</summary>
    public const string RelicStageTicked = "relic.stage.ticked";

    /// <summary>Relic stage tooltip: missing.</summary>
    public const string RelicStageMissing = "relic.stage.missing";

    /// <summary>Relic stage tooltip: a click ticks up to here.</summary>
    public const string RelicTickHint = "relic.tickhint";

    /// <summary>Relic stage tooltip: a click removes the player's tick.</summary>
    public const string RelicUntickHint = "relic.untickhint";

    /// <summary>Relic view: the key may not tick (characters:write missing).</summary>
    public const string RelicScopeHint = "relic.scopehint";

    /// <summary>Relic legend: held.</summary>
    public const string RelicLegendHeld = "relic.legend.held";

    /// <summary>Relic legend: ticked by hand.</summary>
    public const string RelicLegendTicked = "relic.legend.ticked";

    /// <summary>Relic legend: missing.</summary>
    public const string RelicLegendMissing = "relic.legend.missing";

    /// <summary>Relic legend: what a click on a stage does.</summary>
    public const string RelicLegendHint = "relic.legend.hint";

    /// <summary>Teams window: the times tab.</summary>
    public const string TeamsTabTimes = "teams.tab.times";

    /// <summary>Times: heading of the open polls.</summary>
    public const string TimesPolls = "times.polls";

    /// <summary>Times: no open poll.</summary>
    public const string TimesNoPolls = "times.nopolls";

    /// <summary>Times: when a poll closes ({0}).</summary>
    public const string TimesClosesAt = "times.closesat";

    /// <summary>Times: answers so far ({0} of {1}).</summary>
    public const string TimesAnswered = "times.answered";

    /// <summary>Times: answer yes.</summary>
    public const string TimesYes = "times.yes";

    /// <summary>Times: answer maybe.</summary>
    public const string TimesMaybe = "times.maybe";

    /// <summary>Times: answer no.</summary>
    public const string TimesNo = "times.no";

    /// <summary>Times: the best candidate.</summary>
    public const string TimesBest = "times.best";

    /// <summary>Times: fewer yes than the minimum.</summary>
    public const string TimesBelowMin = "times.belowmin";

    /// <summary>Times: the candidate became an event.</summary>
    public const string TimesChosen = "times.chosen";

    /// <summary>Times: the own times say can.</summary>
    public const string TimesFitYes = "times.fit.yes";

    /// <summary>Times: the own times say if needed.</summary>
    public const string TimesFitMaybe = "times.fit.maybe";

    /// <summary>Times: the own times say cannot.</summary>
    public const string TimesFitNo = "times.fit.no";

    /// <summary>Times: the week is still open.</summary>
    public const string TimesFitUnclear = "times.fit.unclear";

    /// <summary>Times: a weekly candidate suits some dates ({0} of {1}).</summary>
    public const string TimesFitMixed = "times.fit.mixed";

    /// <summary>Times: answer the rest from the own times.</summary>
    public const string TimesAnswerFromTimes = "times.answerfromtimes";

    /// <summary>Why "answer from my times" waits: every open date is answered already.</summary>
    public const string TimesFromTimesNoneOpen = "times.fromtimes.noneopen";

    /// <summary>Why "answer from my times" waits: the times say nothing about the open dates.</summary>
    public const string TimesFromTimesNoTimes = "times.fromtimes.notimes";

    /// <summary>Why "answer from my times" waits: an open week needs its plan first.</summary>
    public const string TimesFromTimesWeekFirst = "times.fromtimes.weekfirst";

    /// <summary>Times: which plan holds for an open week ({0}).</summary>
    public const string TimesOpenWeek = "times.openweek";

    /// <summary>Times: a weekly candidate.</summary>
    public const string TimesWeekly = "times.weekly";

    /// <summary>Times: the first date of a weekly candidate ({0}).</summary>
    public const string TimesFromDate = "times.fromdate";

    /// <summary>Times: heading of the own times.</summary>
    public const string TimesMine = "times.mine";

    /// <summary>Times: this week's plan ({0}).</summary>
    public const string TimesThisWeek = "times.thisweek";

    /// <summary>Times: next week's plan ({0}).</summary>
    public const string TimesNextWeek = "times.nextweek";

    /// <summary>Times: the active plan holds ({0}).</summary>
    public const string TimesGrundplan = "times.grundplan";

    /// <summary>Times: no plan chosen for the week.</summary>
    public const string TimesWeekOpen = "times.weekopen";

    /// <summary>Times: no times entered.</summary>
    public const string TimesNoTimes = "times.notimes";

    /// <summary>Times: edit the times on the website.</summary>
    public const string TimesEditOnSite = "times.editonsite";

    /// <summary>Times: label of the plan buttons for next week.</summary>
    public const string TimesSetWeek = "times.setweek";

    /// <summary>Times: heading of the own absences.</summary>
    public const string TimesMyAbsences = "times.myabsences";

    /// <summary>Times: not tonight, every team.</summary>
    public const string TimesNotTonight = "times.nottonight";

    /// <summary>Times: not tonight, this team only.</summary>
    public const string TimesNotTonightTeam = "times.nottonight.team";

    /// <summary>Times: heading over the "not tonight" buttons.</summary>
    public const string TimesTonight = "times.tonight";

    /// <summary>Times: help on what "not tonight" does.</summary>
    public const string TimesTonightHint = "times.tonight.hint";

    /// <summary>Times: asks before "not tonight" goes out.</summary>
    public const string TimesNotTonightConfirm = "times.nottonight.confirm";

    /// <summary>Times: confirm "not tonight".</summary>
    public const string TimesConfirm = "times.confirm";

    /// <summary>Times: heading of the team's next event.</summary>
    public const string TimesEvening = "times.evening";

    /// <summary>Times: no event this week or next.</summary>
    public const string TimesEveningNone = "times.evening.none";

    /// <summary>Times: the core at the start of the next event (arg: the non-zero counts).</summary>
    public const string TimesEveningCore = "times.evening.core";

    /// <summary>Times: one can at the start (arg: 1).</summary>
    public const string TimesCanOne = "times.can.one";

    /// <summary>Times: several can at the start (arg: count).</summary>
    public const string TimesCanMany = "times.can.many";

    /// <summary>Times: one or more can if needed (arg: count).</summary>
    public const string TimesIfNeeded = "times.ifneeded";

    /// <summary>Times: one or more whose week is still open (arg: count).</summary>
    public const string TimesUnclear = "times.unclear";

    /// <summary>Times: one cannot at the start (arg: 1).</summary>
    public const string TimesCannotOne = "times.cannot.one";

    /// <summary>Times: several cannot at the start (arg: count).</summary>
    public const string TimesCannotMany = "times.cannot.many";

    /// <summary>Times: one or more said nothing for the start (arg: count).</summary>
    public const string TimesNoEntry = "times.noentry";

    /// <summary>Times: members without times ({0} of {1}).</summary>
    public const string TimesMissing = "times.missing";

    /// <summary>Times: no member has entered times yet, with their names (arg: names).</summary>
    public const string TimesMissingNames = "times.missing.names";

    /// <summary>Times: no member has entered times yet.</summary>
    public const string TimesMissingAll = "times.missing.all";

    /// <summary>Status menu: one item waits in the teams.</summary>
    public const string StatusOpenItemsOne = "status.openitems.one";

    /// <summary>Status menu: several items wait in the teams ({0}).</summary>
    public const string StatusOpenItemsMany = "status.openitems.many";

    /// <summary>Opt-in (server 1.5): one switch for the drop reports and the spot reports.</summary>
    public const string ShareReports = "config.sharereports";

    /// <summary>What the drop and spot reports send and what not.</summary>
    public const string ShareReportsHint = "config.sharereports.hint";

    /// <summary>Opt-in (server 1.5): report the whole collection.</summary>
    public const string ReportCollection = "config.reportcollection";

    /// <summary>What the collection reports and what turning it off does.</summary>
    public const string ReportCollectionHint = "config.reportcollection.hint";

    /// <summary>Button: send every kind of the collection in full.</summary>
    public const string CollectionSyncAgain = "config.collection.syncagain";

    /// <summary>Why the button is greyed after a full sync.</summary>
    public const string CollectionSyncAgainWait = "config.collection.syncagain.wait";

    /// <summary>Settings: the game holds the full list of achievements only after its window was opened once.</summary>
    public const string AchievementsOpenWindow = "config.achievements.openwindow";

    /// <summary>The goals view, in the menu and as its title.</summary>
    public const string GoalOpen = "goals.open";

    /// <summary>Heading of the open goals.</summary>
    public const string GoalsOpenSection = "goals.section.open";

    /// <summary>Heading of the done goals.</summary>
    public const string GoalsDoneSection = "goals.section.done";

    /// <summary>Heading of every open goal's costs together.</summary>
    public const string GoalsPlanSection = "goals.section.plan";

    /// <summary>No goals at all.</summary>
    public const string GoalsNone = "goals.none";

    /// <summary>Goals exist, none open.</summary>
    public const string GoalsNoneOpen = "goals.none.open";

    /// <summary>A read is running.</summary>
    public const string GoalsLoading = "goals.loading";

    /// <summary>No character logged in.</summary>
    public const string GoalsNotLoggedIn = "goals.notloggedin";

    /// <summary>A 404 on the read.</summary>
    public const string GoalsNotSynced = "goals.notsynced";

    /// <summary>Any other failed read.</summary>
    public const string GoalsError = "goals.error";

    /// <summary>The reminder at the top of the view.</summary>
    public const string GoalsHint = "goals.hint";

    /// <summary>Link to the goals page.</summary>
    public const string GoalsOpenWeb = "goals.openweb";

    /// <summary>What is still missing of a cost.</summary>
    public const string GoalMissing = "goals.missing";

    /// <summary>The singular of <see cref="GoalMissing"/>.</summary>
    public const string GoalMissingOne = "goals.missing.one";

    /// <summary>A cost that is fully held.</summary>
    public const string GoalEnough = "goals.enough";

    /// <summary>Held but not learned.</summary>
    public const string GoalUnused = "goals.unused";

    /// <summary>How many of a wanted quantity are held.</summary>
    public const string GoalHeldOf = "goals.heldof";

    /// <summary>Why a goal is done.</summary>
    public const string GoalDoneHand = "goals.done.hand";

    /// <summary>Why a goal is done.</summary>
    public const string GoalDoneLearned = "goals.done.learned";

    /// <summary>Why a goal is done.</summary>
    public const string GoalDoneHeld = "goals.done.held";

    /// <summary>Which goals a missing cost serves.</summary>
    public const string GoalForGoals = "goals.forgoals";

    /// <summary>The game's context menu of an item.</summary>
    public const string GoalMenuAdd = "goals.menu.add";

    /// <summary>The game's context menu of an item.</summary>
    public const string GoalMenuRemove = "goals.menu.remove";

    /// <summary>The context menu entry for a goal to collect an item to learn.</summary>
    public const string GoalMenuCollect = "goals.menu.collect";

    /// <summary>A goal to collect an item to learn.</summary>
    public const string GoalPurposeCollect = "goals.purpose.collect";

    /// <summary>A goal to learn an item (one of it, done once learned).</summary>
    public const string GoalPurposeLearn = "goals.purpose.learn";

    /// <summary>The state of an open goal to learn something.</summary>
    public const string GoalNotLearned = "goals.notlearned";

    /// <summary>The state of an open goal for one item none of which is held.</summary>
    public const string GoalNotHeld = "goals.notheld";

    /// <summary>The goals block's heading in an item's tooltip.</summary>
    public const string GoalTooltipHeader = "goals.tooltip.header";

    /// <summary>An item that is a goal, in its tooltip.</summary>
    public const string GoalTooltipIsGoal = "goals.tooltip.isgoal";

    /// <summary>An item whose goal is done, in its tooltip.</summary>
    public const string GoalTooltipDone = "goals.tooltip.done";

    /// <summary>An item an open goal costs, and which goals, in its tooltip.</summary>
    public const string GoalTooltipNeededFor = "goals.tooltip.neededfor";

    /// <summary>Chat note after adding.</summary>
    public const string GoalAdded = "goals.added";

    /// <summary>Chat note after removing.</summary>
    public const string GoalRemoved = "goals.removed";

    /// <summary>A 409 on adding.</summary>
    public const string GoalConflict = "goals.conflict";

    /// <summary>A 400 on adding.</summary>
    public const string GoalUnknownItem = "goals.unknownitem";

    /// <summary>A 404 on adding or removing.</summary>
    public const string GoalNeedsSync = "goals.needssync";

    /// <summary>A 429 on adding or removing.</summary>
    public const string GoalBusy = "goals.busy";

    /// <summary>Any other failure on adding or removing.</summary>
    public const string GoalFailed = "goals.failed";

    /// <summary>The team's shared goals tab.</summary>
    public const string TeamsTabGoals = "teams.tab.goals";

    /// <summary>No shared goals.</summary>
    public const string TeamGoalsNone = "teams.goals.none";

    /// <summary>The first way's costs of an item.</summary>
    public const string TeamGoalCost = "teams.goals.cost";

    /// <summary>The team's own goals, in its goals tab.</summary>
    public const string TeamGoalsSection = "teams.teamgoals.section";

    /// <summary>No goals of the team.</summary>
    public const string TeamGoalsNoneSet = "teams.teamgoals.none";

    /// <summary>The own goals members show the team.</summary>
    public const string SharedGoalsSection = "teams.sharedgoals.section";

    /// <summary>Characters still open of those that count.</summary>
    public const string TeamGoalNeeded = "teams.teamgoals.needed";

    /// <summary>The folded part of reached and closed goals.</summary>
    public const string TeamGoalReachedSection = "teams.teamgoals.reachedsection";

    /// <summary>A goal every counting character has.</summary>
    public const string TeamGoalReached = "teams.teamgoals.reached";

    /// <summary>A goal the team closed.</summary>
    public const string TeamGoalClosed = "teams.teamgoals.closed";

    /// <summary>A goal nobody counts for.</summary>
    public const string TeamGoalNobody = "teams.teamgoals.nobody";

    /// <summary>The duty a goal comes from.</summary>
    public const string TeamGoalFrom = "teams.teamgoals.from";

    /// <summary>The team's content of that duty.</summary>
    public const string TeamGoalContent = "teams.teamgoals.content";

    /// <summary>A character without the item and without an answer.</summary>
    public const string TeamGoalStateOpen = "teams.teamgoals.state.open";

    /// <summary>The answer "have".</summary>
    public const string TeamGoalStateHave = "teams.teamgoals.state.have";

    /// <summary>The answer "no interest".</summary>
    public const string TeamGoalStateNoInterest = "teams.teamgoals.state.nointerest";

    /// <summary>Who gave an answer.</summary>
    public const string TeamGoalMarkedBy = "teams.teamgoals.markedby";

    /// <summary>Hover text of the lock: the player hides their numbers.</summary>
    public const string TeamGoalHidden = "teams.teamgoals.hidden";

    /// <summary>The button "have".</summary>
    public const string TeamGoalAnswerHave = "teams.teamgoals.answer.have";

    /// <summary>The button "no interest".</summary>
    public const string TeamGoalAnswerNoInterest = "teams.teamgoals.answer.nointerest";

    /// <summary>The button that takes an answer back.</summary>
    public const string TeamGoalAnswerTakeBack = "teams.teamgoals.answer.takeback";

    /// <summary>Hover text of "have" on a goal to learn.</summary>
    public const string TeamGoalHaveHint = "teams.teamgoals.answer.havehint";

    /// <summary>Team goal table column: the progress of a character.</summary>
    public const string TeamGoalColProgress = "teams.teamgoals.col.progress";

    /// <summary>Team goal table column: the answers the reader may give.</summary>
    public const string TeamGoalColActions = "teams.teamgoals.col.actions";

    /// <summary>The tab of the goals of the character's teams.</summary>
    public const string GoalsFromTeamsSection = "goals.fromteams";

    /// <summary>Which team set a goal of the team.</summary>
    public const string GoalTeamOf = "goals.teamof";

    /// <summary>An own goal that is a goal of a team too.</summary>
    public const string GoalAlsoTeam = "goals.alsoteam";

    /// <summary>The mark of a piece that is an own goal and a goal of teams: {0} the teams.</summary>
    public const string GoalMarkAlsoTeam = "goals.mark.alsoteam";

    /// <summary>"Teilen": the button that chooses which teams see an own goal.</summary>
    public const string GoalShare = "goals.share";

    /// <summary>The heading of the team choice.</summary>
    public const string GoalShareTitle = "goals.share.title";

    /// <summary>Shared: {0} the item, {1} the teams.</summary>
    public const string GoalSharedWith = "goals.share.with";

    /// <summary>Shared with no team any more: {0} the item.</summary>
    public const string GoalSharedNone = "goals.share.none";

    /// <summary>A team or the goal is gone for the player.</summary>
    public const string GoalShareNotFound = "goals.share.notfound";

    /// <summary>The button that removes every done goal at once (<c>goals-clear-done</c>).</summary>
    public const string GoalsClearDone = "goals.cleardone";

    /// <summary>The question before it, for one done goal.</summary>
    public const string GoalsClearDoneAskOne = "goals.cleardone.ask.one";

    /// <summary>The question before it, for several: {0} how many.</summary>
    public const string GoalsClearDoneAskMany = "goals.cleardone.ask.many";

    /// <summary>The button that removes them after the question.</summary>
    public const string GoalsClearDoneYes = "goals.cleardone.yes";

    /// <summary>One done goal went.</summary>
    public const string GoalsClearedOne = "goals.cleared.one";

    /// <summary>Several done goals went: {0} how many.</summary>
    public const string GoalsClearedMany = "goals.cleared.many";

    /// <summary>There was no done goal left on the server.</summary>
    public const string GoalsClearedNone = "goals.cleared.none";

    /// <summary>The done tab when no goal is done.</summary>
    public const string GoalsNoneDone = "goals.none.done";

    /// <summary>A purchase advisor step for a piece the BiS needs that is no stronger on its own (<c>for_bis</c>).</summary>
    public const string AdvisorForBis = "advisor.forbis";

    /// <summary>What an exchange item is exchanged for: {0} the list.</summary>
    public const string GoalBuys = "goals.buys";

    /// <summary>The list of what it buys and one item more: {0} the list.</summary>
    public const string GoalBuysMoreOne = "goals.buys.more.one";

    /// <summary>The list of what it buys and more items: {0} the list, {1} how many more.</summary>
    public const string GoalBuysMore = "goals.buys.more";

    /// <summary>The teams an own goal is shown to.</summary>
    public const string GoalInTeams = "goals.inteams";

    /// <summary>An own goal shown to no team, said on the card where the player has teams to share with.</summary>
    public const string GoalNotShared = "goals.notshared";

    /// <summary>The context menu entry for a goal of a team, with several teams.</summary>
    public const string GoalMenuTeam = "goals.menu.team";

    /// <summary>The context menu entry for a goal of a team, with one team.</summary>
    public const string GoalMenuTeamOne = "goals.menu.teamone";

    /// <summary>Chat note after setting a goal of a team.</summary>
    public const string TeamGoalSet = "goals.teamset";

    /// <summary>A 403 on a goal of the team.</summary>
    public const string TeamGoalForbidden = "goals.team.forbidden";

    /// <summary>A 409 on a goal of the team.</summary>
    public const string TeamGoalConflict = "goals.team.conflict";

    /// <summary>A 400 on setting a goal of the team.</summary>
    public const string TeamGoalUnknown = "goals.team.unknown";

    /// <summary>A 404 on a goal of the team.</summary>
    public const string TeamGoalNotFound = "goals.team.notfound";

    /// <summary>Any other failure on a goal of the team.</summary>
    public const string TeamGoalFailed = "goals.team.failed";

    /// <summary>How many each character is to have, for a goal of the team that unlocks nothing.</summary>
    public const string TeamGoalQty = "goals.team.qty";

    /// <summary>Setting a goal of the team: the team it is for.</summary>
    public const string TeamGoalQtyFor = "goals.team.qty.for";

    /// <summary>Setting a goal of the team: how many each character is to have.</summary>
    public const string TeamGoalQtyQuestion = "goals.team.qty.question";

    /// <summary>Setting a goal of the team: the button.</summary>
    public const string TeamGoalQtySet = "goals.team.qty.set";

    /// <summary>Changing how many a goal of the team asks for: the button on the goal and the dialog's title.</summary>
    public const string TeamGoalQtyChange = "goals.team.qty.change";

    /// <summary>Changing how many a goal of the team asks for: the dialog's button.</summary>
    public const string TeamGoalQtyApply = "goals.team.qty.apply";

    /// <summary>The quantity was changed: {0} the item, {1} how many each character needs now.</summary>
    public const string TeamGoalQtyChanged = "goals.team.qty.changed";

    /// <summary>The quantity cannot be changed (a goal to learn, a unique item, a closed goal).</summary>
    public const string TeamGoalQtyConflict = "goals.team.qty.conflict";

    /// <summary>How many of a goal's item the character holds.</summary>
    public const string GoalHeld = "goals.held";

    /// <summary>The quantity dialog's question.</summary>
    public const string GoalQtyQuestion = "goals.qty.question";

    /// <summary>What the bags hold, in the quantity dialog.</summary>
    public const string GoalQtyInBags = "goals.qty.inbags";

    /// <summary>A quantity not above what is held.</summary>
    public const string GoalQtyHeldAlready = "goals.qty.heldalready";

    /// <summary>The quantity dialog's button.</summary>
    public const string GoalQtyAdd = "goals.qty.add";

    /// <summary>The quantity dialog's cancel button.</summary>
    public const string GoalQtyCancel = "goals.qty.cancel";

    /// <summary>Consent dialog of 1.3.0: heading.</summary>
    public const string ConsentHeading = "consent.heading";

    /// <summary>Consent dialog: what it asks.</summary>
    public const string ConsentIntro = "consent.intro";

    /// <summary>Consent dialog: save the choice.</summary>
    public const string ConsentApply = "consent.apply";

    /// <summary>Main window rail (2.0): the overview page.</summary>
    public const string NavOverview = "nav.overview";

    /// <summary>Main window rail: the gear page (BiS, advisor, preview).</summary>
    public const string NavGear = "nav.gear";

    /// <summary>Main window rail: the gearset reconciliation page.</summary>
    public const string NavReview = "nav.review";

    /// <summary>Main window rail: what the plugin may send.</summary>
    public const string NavSharing = "nav.sharing";

    /// <summary>Main window rail: the settings page.</summary>
    public const string NavSettings = "nav.settings";

    /// <summary>Main window rail: the group heading over the character's own pages.</summary>
    public const string NavGroupCharacter = "nav.group.character";

    /// <summary>Main window rail: the group heading over the team pages.</summary>
    public const string NavGroupTeam = "nav.group.team";

    /// <summary>Main window rail: the group heading over the plugin's own pages.</summary>
    public const string NavGroupPlugin = "nav.group.plugin";

    /// <summary>Main window, gear page: the tab with the preview of what will be sent.</summary>
    public const string GearTabPreview = "gear.tab.preview";

    /// <summary>Settings page: the hint in the search field.</summary>
    public const string SettingsSearchHint = "settings.search.hint";

    /// <summary>Overview page: the card listing what waits for the player.</summary>
    public const string OverviewToDo = "overview.todo";
}
