using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RimWorks.Pickle.Evidence;
using RimWorks.Pickle.Runtime;
using RimWorks.Pickle.UI;
using RimWorld;
using Verse;

namespace RimWorks.Pickle.Vanilla;

/// <summary>Clicking, keys, tabs, windows and selection, the steps every scenario builds on.</summary>
[PickleSteps]
public class UiSteps {
  private const string Nothing = "(none)";

  private float? scaleBeforeScenario;

  /// <summary>Returns to the main menu, waiting out any running long event first.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Waits out any long event before tearing the world down: a world-renderer layer that
  // regenerates across frames reads freed tile arrays afterwards, which is a signal 11.
  [Given("the main menu is open")]
  public async Task MainMenuIsOpen(PickleContext ctx) {
    await ctx.WaitUntil(() => !LongEventHandler.AnyEventNowOrWaiting, 60f);

    if (Current.ProgramState != ProgramState.Entry) {
      GenScene.GoToMainMenu();
    }

    await ctx.WaitUntil(
        () => Current.ProgramState == ProgramState.Entry
            && Find.UIRoot is UIRoot_Entry
            && !LongEventHandler.AnyEventNowOrWaiting,
        60f);

    // The menu only draws when nothing dialog-layer covers it, so a page left open by an
    // earlier scenario would make every click here miss.
    CloseAllDialogs(ctx);
    await ctx.WaitFrames(2);
  }

  /// <summary>Clicks the UI element registered under a tag.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="tag">The tag the target element was registered under.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I click {string}")]
  public async Task ClickTag(PickleContext ctx, string tag) {
    await ctx.Click(tag);
  }

  /// <summary>Clicks a button by its label.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="label">The button's label.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I click button {string}")]
  public async Task ClickButton(PickleContext ctx, string label) {
    await ctx.Click($"btn:{label}");
  }

  /// <summary>Clicks a button by the translation key its label comes from.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="key">The translation key of the button's label.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Buttons are captured under the label the game drew, which is the player's language. A
  // scenario that spells the label out only runs on the language it was written in.
  [When("I click button keyed {string}")]
  public async Task ClickButtonKeyed(PickleContext ctx, string key) {
    ctx.Require(
        key.CanTranslate(),
        $"no translation is loaded for '{key}', so no label can be built from it. "
            + $"active language: {LanguageDatabase.activeLanguage?.FriendlyNameEnglish ?? Nothing}");

    await ClickButton(ctx, key.Translate());
  }

  /// <summary>Changes the interface scale the way the Options page does, for the scenario only.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="percent">The scale to set, in percent; 100 is unscaled.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Writing Prefs.UIScale is not enough, and a scenario that only writes it tests nothing. Widgets
  // are laid out in UI.screenWidth/screenHeight, two cached fields that only Root.OnGUI recomputes,
  // and a window already open keeps the rect it was given in the old space until something tells it
  // the resolution moved. A tag recorded from such a rect points where nothing is drawn any more,
  // and the click that follows misses for a reason that has nothing to do with the conversion under
  // test. So: write it, drop the label widths measured at the old scale, let frames pass for the
  // fields, lay the open windows out again as WindowStack.AdjustWindowsIfResolutionChanged does,
  // and refuse to continue if the GUI space did not follow.
  //
  // Prefs.Save is never called and the hook below puts the value back, so a run leaves the player's
  // scale as it found it.
  [Given("the interface scale is {int} percent")]
  public async Task InterfaceScaleIs(PickleContext ctx, int percent) {
    scaleBeforeScenario ??= Prefs.UIScale;

    Prefs.UIScale = percent / 100f;
    GenUI.ClearLabelWidthCache();
    await ctx.WaitFrames(2);

    foreach (Window window in OpenWindows().ToList()) {
      window.Notify_ResolutionChanged();
    }

    await ctx.WaitFrames(5);

    int expected = UnityEngine.Mathf.RoundToInt(UnityEngine.Screen.height / Prefs.UIScale);
    ctx.Require(
        Verse.UI.screenHeight == expected,
        $"the GUI space did not follow the scale: UI.screenHeight is {Verse.UI.screenHeight}, and "
        + $"{UnityEngine.Screen.height} pixels at {Prefs.UIScale:0.##} make {expected}. Every rect "
        + "measured now still belongs to the old layout");
  }

  /// <summary>Puts the interface scale back, so one scenario's scale cannot reach the next.</summary>
  [AfterScenario]
  public void RestoreInterfaceScale() {
    if (scaleBeforeScenario is float previous) {
      Prefs.UIScale = previous;
      scaleBeforeScenario = null;
    }
  }

  /// <summary>Clicks a button on a window of this type whenever it opens, rather than suppressing it.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="windowType">The window's simple type name, such as <c>Dialog_MessageBox</c>.</param>
  /// <param name="button">The label on the button to click.</param>
  [Given("a window {string} is answered with {string}")]
  public void AnswerWindow(PickleContext ctx, string windowType, string button) {
    DialogAnswering.Answer(windowType, button);
  }

  /// <summary>Forgets the scenario's window answers, so they cannot reach the next one.</summary>
  [AfterScenario]
  public void ClearWindowAnswers() {
    DialogAnswering.Reset();
  }

  /// <summary>Presses a key.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="key">The key to press.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I press key {string}")]
  public async Task PressKey(PickleContext ctx, string key) {
    await ctx.PressKey(key);
  }

  /// <summary>Hovers the UI element registered under a tag.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="tag">The tag the target element was registered under.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I hover {string}")]
  public async Task HoverTag(PickleContext ctx, string tag) {
    await ctx.Hover(tag);
  }

  /// <summary>Switches the main tabs root to the named tab.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="tabName">The tab's def name or label.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I open the {string} tab")]
  public async Task OpenTab(PickleContext ctx, string tabName) {
    MainButtonDef? tab = FindTab(tabName);
    if (tab == null) {
      throw new InvalidOperationException(
          $"no tab matches '{tabName}'. available tabs: {DescribeTabs()}");
    }

    Find.MainTabsRoot.SetCurrentTab(tab, playSound: false);
    await ctx.WaitFrames(2);
  }

  /// <summary>Asserts a window with the given type name is open.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="windowName">The window's type name.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // A page transition takes more than the one frame this used to wait, and how many more
  // depends on the machine, so it waits on the window rather than on a frame count.
  [Then("window {string} is open")]
  public async Task AssertWindowOpen(PickleContext ctx, string windowName) {
    await ctx.AssertEventually(
        () => IsWindowOpen(windowName),
        () => $"window '{windowName}' should be open; open windows: {DescribeOpenWindows()}");
  }

  /// <summary>Asserts a window with the given type name is not open.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="windowName">The window's type name.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [Then("window {string} is closed")]
  public async Task AssertWindowClosed(PickleContext ctx, string windowName) {
    await ctx.AssertEventually(
        () => !IsWindowOpen(windowName),
        () => $"window '{windowName}' should be closed; open windows: {DescribeOpenWindows()}");
  }

  /// <summary>Asserts a window of the given type drew a label containing the text.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="windowName">The window's type name.</param>
  /// <param name="text">The text a label should contain.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [Then("window {string} shows a label containing {string}")]
  public async Task AssertWindowShowsLabel(PickleContext ctx, string windowName, string text) {
    await ctx.AssertEventually(
        () => LabelsDrawnBy(windowName).Any(label => label.Contains(text)),
        () => $"window '{windowName}' should draw a label containing '{text}'; it drew: {DescribeLabels(windowName)}");
  }

  /// <summary>Asserts a window of the given type drew labels, and none of them contains the text.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="windowName">The window's type name.</param>
  /// <param name="text">The text no label may contain.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [Then("window {string} shows no label containing {string}")]
  public async Task AssertWindowShowsNoLabel(PickleContext ctx, string windowName, string text) {
    await ctx.AssertEventually(
        () => LabelsDrawnBy(windowName).Count > 0,
        () => $"window '{windowName}' drew no label to check; open windows: {DescribeOpenWindows()}");

    List<string> matching = [.. LabelsDrawnBy(windowName).Where(label => label.Contains(text))];
    ctx.Assert(
        matching.Count == 0,
        matching.Count == 0 ? null : $"window '{windowName}' should draw no label containing '{text}'; it drew: {string.Join(" | ", matching)}");
  }

  /// <summary>Selects a thing on the map by label, bypassing a real click.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="label">The thing's label, or a pawn's short name.</param>
  [When("I select {string}")]
  public void Select(PickleContext ctx, string label) {
    Map map = RequireMap(ctx);
    Thing thing = RequireSelectableThing(map, label);

    // Semantic selection: sets Find.Selector state directly, not a real click.
    Find.Selector.ClearSelection();
    Find.Selector.Select(thing, playSound: false);
  }

  /// <summary>Runs the gizmo with the given label on the current selection.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="label">The gizmo's label.</param>
  [When("I click gizmo {string}")]
  public void ClickGizmo(PickleContext ctx, string label) {
    Command command = RequireGizmo(label);
    command.ProcessInput(null!);
  }

  /// <summary>Closes every open window except the runner's own.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [When("I close all dialogs")]
  public void CloseAllDialogs(PickleContext ctx) {
    List<Window> toClose = [.. OpenWindows().Where(w => w is not RunnerWindow)];

    foreach (Window window in toClose) {
      Find.WindowStack.TryRemove(window, doCloseSound: false);
    }
  }

  /// <summary>Closes every window the runner does not own and drops every one that opens afterwards, the scenario's own included, until the scenario ends.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Closing once is not enough on a real load order: a log viewer that tails errors, or a mod
  // that reopens its notice, is back on the next frame and sits over the button a click step is
  // aiming at. The miss then reads as "the window never opened", which blames the wrong mod.
  [Given("the screen is clear")]
  public async Task ScreenIsClear(PickleContext ctx) {
    WindowSuppression.Begin();

    foreach (Window window in OpenWindows().Where(w => !WindowSuppression.IsOwn(w)).ToList()) {
      Find.WindowStack.TryRemove(window, doCloseSound: false);
    }

    await ctx.WaitFrames(2);
  }

  /// <summary>Lets the game open its own windows again, undoing <c>the screen is clear</c>.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [When("windows are allowed to open again")]
  public void AllowWindows(PickleContext ctx) {
    WindowSuppression.End();
  }

  /// <summary>Asserts the inspect pane's label contains a substring.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="expectedSubstring">The substring the label should contain.</param>
  [Then("the inspect pane shows {string}")]
  public void AssertInspectPaneShows(PickleContext ctx, string expectedSubstring) {
    Thing? selected = Find.Selector.SingleSelectedThing;
    string actualLabel = selected?.LabelCap ?? "(nothing selected)";
    ctx.Assert(
        actualLabel.IndexOf(expectedSubstring, StringComparison.OrdinalIgnoreCase) >= 0,
        $"inspect pane should show '{expectedSubstring}'; actually showing: {actualLabel}");
  }

  /// <summary>Opens an inspect tab on the selected thing, naming it by type or label key.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="tabName">The tab's type name, its label key, or the short form of either.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Named by type or label key, never by the translated label a player reads, so a scenario
  // written here still passes under a language mod. OpenTab switches the main tabs root to
  // Inspect on its own and toggles only a closed tab, so reopening an open tab is a no-op.
  [When("I open the {string} inspect tab")]
  public async Task OpenInspectTab(PickleContext ctx, string tabName) {
    List<InspectTabBase> tabs = RequireInspectTabs(ctx);
    InspectTabBase tab = RequireInspectTab(tabs, tabName);

    bool openable = tab.IsVisible && !tab.Hidden;
    ctx.Require(
        openable,
        openable
            ? string.Empty
            : $"inspect tab '{tabName}' is on the selection but hidden, so no player could open it. "
                + $"available tabs: {DescribeInspectTabs(tabs)}");

    InspectPaneUtility.OpenTab(tab.GetType());
    await ctx.WaitFrames(2);

    ctx.Assert(
        InspectPane().OpenTabType == tab.GetType(),
        $"inspect tab '{tabName}' should be open; open tab: {DescribeOpenInspectTab()}");
  }

  /// <summary>Asserts the named inspect tab is the one currently open.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="tabName">The tab's type name, its label key, or the short form of either.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  // Waits the way 'window is open' does: a tab opened by a real click lands a frame or two
  // after the click, and asserting straight away would race it.
  [Then("the {string} inspect tab is open")]
  public async Task AssertInspectTabOpen(PickleContext ctx, string tabName) {
    List<InspectTabBase> tabs = RequireInspectTabs(ctx);
    InspectTabBase tab = RequireInspectTab(tabs, tabName);

    await ctx.AssertEventually(
        () => InspectPane().OpenTabType == tab.GetType(),
        () => $"inspect tab '{tabName}' should be open; open tab: {DescribeOpenInspectTab()}");
  }

  /// <summary>Asserts no error has been logged since <see cref="LogWatch"/> was armed.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [Then("no errors were logged")]
  public void AssertNoErrorsLogged(PickleContext ctx) {
    ctx.Assert(
        LogWatch.ErrorCount == 0,
        $"expected no errors logged; got {LogWatch.ErrorCount}: {string.Join(" | ", LogWatch.ErrorsSinceArmed)}");
  }

  /// <summary>Asserts no error was logged before Pickle's first scenario of the process. It reads what
  /// RimLogging saw, so an error that never went through RimLogging or Verse.Log is not counted.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [Then("no errors were logged while the game started")]
  public void AssertNoBootErrorsLogged(PickleContext ctx) {
    int total = LogWatch.BootErrorTotal;
    IReadOnlyList<string> errors = LogWatch.BootErrors;
    string shown = total > errors.Count ? $", the first {errors.Count} shown" : string.Empty;
    ctx.Assert(
        total == 0,
        $"expected no errors logged while the game started; got {total}{shown}: {string.Join(" | ", errors)}");
  }

  /// <summary>Asserts at least one warning matching a substring was logged.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="substring">The substring to look for, case insensitive.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [Then("a warning matching {string} was logged")]
  public async Task AssertWarningLogged(PickleContext ctx, string substring) {
    await ctx.AssertEventually(
        () => WarningsMatching(substring).Count > 0,
        () => $"expected a warning matching '{substring}'; logged: {DescribeWarnings()}");
  }

  /// <summary>Asserts no warning matching a substring was logged. Vanilla warns constantly,
  /// so this is scoped to a substring an author names rather than a blanket check.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="substring">The substring that must not appear, case insensitive.</param>
  [Then("no warning matching {string} was logged")]
  public void AssertNoWarningLogged(PickleContext ctx, string substring) {
    RequireWarningsNotDropped(ctx);
    List<string> matches = WarningsMatching(substring);
    ctx.Assert(
        matches.Count == 0,
        $"expected no warning matching '{substring}'; got {matches.Count}: {string.Join(" | ", matches)}");
  }

  /// <summary>Asserts an exact number of warnings matching a substring were logged.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="expectedCount">The exact count of matching warnings expected.</param>
  /// <param name="substring">The substring to match, case insensitive.</param>
  [Then("{int} warnings matching {string} were logged")]
  public void AssertWarningCount(PickleContext ctx, int expectedCount, string substring) {
    List<string> matches = WarningsMatching(substring);
    ctx.Assert(
        matches.Count == expectedCount,
        $"expected {expectedCount} warning(s) matching '{substring}'; got {matches.Count}: {string.Join(" | ", matches)}");
  }

  /// <summary>Logs a warning from this assembly, so a scenario can assert on attribution.</summary>
  /// <remarks>
  /// Attribution cannot be asserted against a warning nobody controls: in a staged set the only
  /// mods that warn at all are the framework ones, and a third-party warning depends on that
  /// mod's own behaviour and timing. This produces one on demand, inside the scenario, carrying
  /// this mod's identity - which is what the assertions around it need in order to mean anything.
  /// </remarks>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [When("Pickle logs a warning for its own tests")]
  public void LogTestWarning(PickleContext ctx) {
    Log.Warning("pickle-attribution-canary");
  }

  /// <summary>Asserts at least one warning attributed to a mod was logged.</summary>
  /// <remarks>
  /// The counterpart of <c>no warnings from mod</c>, and the only way a scenario can prove that
  /// attribution is looked at rather than merely not contradicted: a check that never matches
  /// passes the negative form for the wrong reason, and nothing in a report shows the difference.
  /// </remarks>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="modName">The mod's name or packageId, as every other mod step takes it.</param>
  /// <returns>A task that completes once the warning arrives, faulted when it never does.</returns>
  [Then("a warning from mod {string} was logged")]
  public async Task AssertWarningFromMod(PickleContext ctx, string modName) {
    ModContentPack? mod = ModPackLookup.Find(modName);
    ctx.Require(
        mod != null,
        $"mod '{modName}' is not loaded. loaded mods: {ModLookup.DescribeLoadOrder()}; " +
        $"warnings seen from: {DescribeObservedMods()}");

    await ctx.AssertEventually(
        () => LogWatch.WarningsSinceArmed
            .Any(w => string.Equals(w.Mod, mod!.Name, StringComparison.OrdinalIgnoreCase)),
        () => $"expected a warning from mod '{mod!.Name}'; warnings seen from: {DescribeObservedMods()}");
  }

  /// <summary>Asserts no warning attributed to a mod was logged.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="modName">The mod's name or packageId, as every other mod step takes it.</param>
  [Then("no warnings from mod {string}")]
  public void AssertNoWarningsFromMod(PickleContext ctx, string modName) {
    ModContentPack? mod = ModPackLookup.Find(modName);
    ctx.Require(
        mod != null,
        $"mod '{modName}' is not loaded. loaded mods: {ModLookup.DescribeLoadOrder()}; " +
        $"warnings seen from: {DescribeObservedMods()}");
    RequireWarningsNotDropped(ctx);

    // RimLogging attributes an entry to the mod's display name, while every neighbouring step
    // takes a name or a packageId. So resolve first and compare against the resolved name.
    List<string> matches = [.. LogWatch.WarningsSinceArmed
        .Where(w => string.Equals(w.Mod, mod!.Name, StringComparison.OrdinalIgnoreCase))
        .Select(w => w.Message)];
    ctx.Assert(
        matches.Count == 0,
        matches.Count == 0
            ? string.Empty
            : $"expected no warnings attributed to '{mod!.Name}'; got {matches.Count}: "
                + $"{string.Join(" | ", matches)}. warnings seen from: {DescribeObservedMods()}");
  }

  /// <summary>Captures the current frame to a file and attaches it to the report.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="name">The name to give the attachment.</param>
  /// <returns>A task that completes when the step finishes. A failed assertion faults it.</returns>
  [When("I take a screenshot {string}")]
  public async Task TakeScreenshot(PickleContext ctx, string name) {
    // PickleContext exposes no feature/scenario name, so "manual" plus the given
    // name is the best available stand-in for a stable, traceable file name.
    string path = ScreenshotCapture.BuildScreenshotPath("manual", name, 0);
    await ScreenshotCapture.CaptureToFile(path);
    ctx.Attach(name, path);
  }

  private static MainButtonDef? FindTab(string name) {
    List<MainButtonDef> tabs = DefDatabase<MainButtonDef>.AllDefsListForReading;

    foreach (MainButtonDef tab in tabs) {
      if (string.Equals(tab.defName, name, StringComparison.OrdinalIgnoreCase)) {
        return tab;
      }
    }

    foreach (MainButtonDef tab in tabs) {
      if (tab.label != null && string.Equals(tab.label, name, StringComparison.OrdinalIgnoreCase)) {
        return tab;
      }
    }

    return null;
  }

  private static string DescribeTabs() {
    IEnumerable<string> described = DefDatabase<MainButtonDef>.AllDefsListForReading
        .Select(t => t.label != null && !string.Equals(t.label, t.defName, StringComparison.OrdinalIgnoreCase)
            ? $"{t.defName} ('{t.label}')"
            : t.defName)
        .OrderBy(n => n);

    return string.Join(", ", described);
  }

  private static IEnumerable<Window> OpenWindows() => Find.WindowStack?.Windows ?? [];

  private static bool IsWindowOpen(string windowName) {
    foreach (Window window in OpenWindows()) {
      if (string.Equals(window.GetType().Name, windowName, StringComparison.OrdinalIgnoreCase)) {
        return true;
      }
    }

    return false;
  }

  private static List<string> LabelsDrawnBy(string windowName) {
    return [.. OpenWindows()
        .Where(w => string.Equals(w.GetType().Name, windowName, StringComparison.OrdinalIgnoreCase))
        .SelectMany(PickleUI.LabelsDrawnBy)];
  }

  private static string DescribeLabels(string windowName) {
    List<string> labels = LabelsDrawnBy(windowName);
    return labels.Count == 0 ? Nothing : string.Join(" | ", labels);
  }

  private static string DescribeOpenWindows() {
    List<string> names = [.. OpenWindows()
        .Select(w => w.GetType().Name)
        .OrderBy(n => n)];

    return names.Count == 0 ? Nothing : string.Join(", ", names);
  }

  private static List<string> WarningsMatching(string substring) {
    return [.. LogWatch.WarningsSinceArmed
        .Where(w => w.Message.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
        .Select(w => w.Message)];
  }

  private static string DescribeWarnings() {
    return LogWatch.WarningsSinceArmed.Count == 0
        ? Nothing
        : string.Join(" | ", LogWatch.WarningsSinceArmed.Select(w => w.Message));
  }

  private static string DescribeObservedMods() {
    List<string> mods = [.. LogWatch.WarningsSinceArmed
        .Select(w => w.Mod)
        .OfType<string>()
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)];

    return mods.Count == 0 ? Nothing : string.Join(", ", mods);
  }

  // A "no warning" step cannot tell an empty buffer from a wiped one once the 50-slot ring
  // has evicted entries recorded after Arm: the one it was looking for could be the one gone.
  private static void RequireWarningsNotDropped(PickleContext ctx) {
    long dropped = LogWatch.WarningsDroppedSinceArmed;
    ctx.Require(
        dropped == 0,
        $"{dropped} warning(s) rolled out of the buffer since this scenario armed; " +
        "cannot tell an absent warning from a dropped one");
  }

  private static Thing RequireSelectableThing(Map map, string label) {
    foreach (Thing thing in map.listerThings.AllThings) {
      if (thing is Pawn pawn
          && string.Equals(pawn.Name?.ToStringShort, label, StringComparison.OrdinalIgnoreCase)) {
        return thing;
      }

      if (string.Equals(thing.LabelCap, label, StringComparison.OrdinalIgnoreCase)) {
        return thing;
      }
    }

    throw new InvalidOperationException(
        $"no selectable thing labeled '{label}' on the map. nearby candidates: {DescribeSelectableThings(map)}");
  }

  private static string DescribeSelectableThings(Map map) {
    List<string> labels = [.. map.listerThings.AllThings
        .Select(t => t is Pawn p ? p.Name?.ToStringShort ?? p.LabelCap : t.LabelCap)
        .Where(l => !string.IsNullOrEmpty(l))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .Take(20)];

    return labels.Count == 0 ? Nothing : string.Join(", ", labels);
  }

  private static Command RequireGizmo(string label) {
    List<Gizmo> gizmos = [.. Find.Selector.SelectedObjectsListForReading
        .OfType<Thing>()
        .SelectMany(t => t.GetGizmos())];

    foreach (Gizmo gizmo in gizmos) {
      if (gizmo is Command command
          && string.Equals(command.LabelCap, label, StringComparison.OrdinalIgnoreCase)) {
        return command;
      }
    }

    throw new InvalidOperationException(
        $"no gizmo labeled '{label}' on the current selection. available gizmos: {DescribeGizmos(gizmos)}");
  }

  private static string DescribeGizmos(IEnumerable<Gizmo> gizmos) {
    List<string> labels = [.. gizmos.OfType<Command>()
        .Select(c => c.LabelCap)
        .Where(l => !string.IsNullOrEmpty(l))
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)];

    return labels.Count == 0 ? Nothing : string.Join(", ", labels);
  }

  private static MainTabWindow_Inspect InspectPane() {
    return (MainTabWindow_Inspect)MainButtonDefOf.Inspect.TabWindow;
  }

  // The map guard runs first because CurTabs reaches Find.Selector through
  // ((UIRoot_Play)UIRoot).mapUI, which is an InvalidCastException at the main menu rather
  // than a null. Past that, CurTabs is null for anything but a single selected thing, and
  // null again while screenshot mode hides the pane. Both read as "no tabs" here, so the
  // requirement names what is selected rather than leaving an author with a null.
  private static List<InspectTabBase> RequireInspectTabs(PickleContext ctx) {
    RequireMap(ctx);

    IEnumerable<InspectTabBase>? tabs = InspectPane().CurTabs;
    ctx.Require(
        tabs != null,
        "no inspect tabs are available; the pane needs exactly one thing selected. " +
        $"selected: {DescribeSelection()}");

    List<InspectTabBase> list = [.. tabs!];
    ctx.Require(list.Count > 0, $"'{DescribeSelection()}' has no inspect tabs at all");

    return list;
  }

  // Three passes, widening only when the narrower one finds nothing: the exact type name,
  // then the exact label key, then the short form of either. A tie inside one pass is an
  // author's ambiguity, not a pick Pickle should make for them.
  private static InspectTabBase RequireInspectTab(List<InspectTabBase> tabs, string name) {
    foreach (Func<InspectTabBase, bool> match in InspectTabMatchers(name)) {
      List<InspectTabBase> hits = [.. tabs.Where(match)];

      if (hits.Count == 1) {
        return hits[0];
      }

      if (hits.Count > 1) {
        throw new InvalidOperationException(
            $"'{name}' matches {hits.Count} inspect tabs: {DescribeInspectTabs(hits)}. " +
            "name one by its full type name");
      }
    }

    throw new InvalidOperationException(
        $"no inspect tab matches '{name}' on the current selection. " +
        $"available tabs: {DescribeInspectTabs(tabs)}");
  }

  private static IEnumerable<Func<InspectTabBase, bool>> InspectTabMatchers(string name) {
    yield return t => SameName(t.GetType().Name, name) || SameName(t.GetType().FullName, name);
    yield return t => SameName(t.labelKey, name);

    // "Gear" for ITab_Pawn_Gear or the TabGear label key. Both are identifiers, so this
    // stays a shorthand for a type or a key and never matches the label a player sees.
    yield return t => t.GetType().Name.EndsWith($"_{name}", StringComparison.OrdinalIgnoreCase)
        || SameName(t.labelKey, $"Tab{name}");
  }

  private static bool SameName(string? actual, string expected) {
    return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
  }

  private static string DescribeInspectTabs(IEnumerable<InspectTabBase> tabs) {
    List<string> described = [.. tabs
        .Select(DescribeInspectTab)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)];

    return described.Count == 0 ? Nothing : string.Join(", ", described);
  }

  private static string DescribeInspectTab(InspectTabBase tab) {
    string name = tab.GetType().Name;
    string label = tab.labelKey == null ? name : $"{name} ('{tab.labelKey}')";

    return tab.IsVisible && !tab.Hidden ? label : $"{label} [hidden]";
  }

  private static string DescribeOpenInspectTab() {
    return InspectPane().OpenTabType?.Name ?? Nothing;
  }

  private static string DescribeSelection() {
    List<string> labels = [.. Find.Selector.SelectedObjectsListForReading
        .Select(o => o is Thing t ? t.LabelCap : o.GetType().Name)
        .Where(l => !string.IsNullOrEmpty(l))];

    return labels.Count == 0 ? Nothing : string.Join(", ", labels);
  }

  private static Map RequireMap(PickleContext ctx) {
    Map? map = Find.CurrentMap;
    ctx.Require(map != null, "no current map is loaded; load a save first with 'the save ... is loaded'");
    return map!;
  }
}
