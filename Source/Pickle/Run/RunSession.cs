using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using RimWorks.Pickle.Autorun;
using RimWorks.Pickle.Core;
using RimWorks.Pickle.Core.Discovery;
using RimWorks.Pickle.Core.Fixtures;
using RimWorks.Pickle.Core.Model;
using RimWorks.Pickle.Core.Run;
using RimWorks.Pickle.Core.Steps;
using RimWorks.Pickle.Evidence;
using RimWorks.Pickle.Hosting;
using RimWorks.Pickle.Runtime;
using Log = RimWorks.RimLogging.Log;

namespace RimWorks.Pickle.Run;

/// <summary>Runs a feature's scenarios one step at a time against the live game, tracking progress,
/// retries, breaks and cancellation for whatever is watching.</summary>
public class RunSession {
  /// <summary>The scenario seed used when neither <c>-pickle-seed</c> nor an <c>@seed:</c> tag sets one.</summary>
  // Arbitrary fixed constant so a run with no -pickle-seed is still deterministic
  // run to run, matching what -pickle-seed=42 would produce.
  public const int DefaultSeed = 42;

  private const float FixtureStepTimeoutSeconds = 180f;

  private const string RoundTripSaveName = "__pickle_roundtrip";

  private const string WatchTag = "@watch";

  private readonly StepTable stepTable;
  private readonly PickleDriver driver;
  private readonly List<Type> stepsTypes;
  private readonly int runSeed;
  private readonly int runRetries;
  private readonly Dictionary<Type, object> scenarioInstanceCache = new();

  private IReadOnlyList<DiscoveredSuite> suites;
  private List<StepResult> currentStepResults = new();
  private string? currentLoadedFixture;
  private string? currentLoadedQuickstart;
  private string currentOwningMod = string.Empty;
  private TagSet currentScenarioTags = new TagSet(Array.Empty<string>());

  /// <summary>Initializes a new instance.</summary>
  /// <param name="stepTable">The step definitions to resolve each scenario's steps against.</param>
  /// <param name="driver">The driver that pumps waits and runs steps on the main thread.</param>
  /// <param name="suites">The discovered suites, used to resolve a fixture against the mod that owns it.</param>
  /// <param name="stepsTypes">The step classes to scan for <c>[BeforeScenario]</c> and <c>[AfterScenario]</c> hooks.</param>
  /// <param name="runSeed">The scenario seed used when a scenario has no <c>@seed:</c> tag of its own.</param>
  /// <param name="runRetries">How many extra attempts a failed scenario gets when it has no <c>@retry:</c> tag of its own.</param>
  public RunSession(
      StepTable stepTable,
      PickleDriver driver,
      IReadOnlyList<DiscoveredSuite> suites,
      List<Type> stepsTypes,
      int runSeed = DefaultSeed,
      int runRetries = 0) {
    this.stepTable = stepTable;
    this.driver = driver;
    this.suites = suites;
    this.stepsTypes = stepsTypes;
    this.runSeed = runSeed;
    this.runRetries = runRetries;

    // Only the dev smokes armed this before, so every click step in a real run saw an
    // empty store and failed with "no tags recorded this frame".
    if (HostRegistry.TryGet(out IGameInput? input)) {
      input!.StartTagRecording();
    }

    RegisterBuiltInEngineSteps();
  }

  /// <summary>The name of the feature currently running.</summary>
  public string CurrentFeatureName { get; private set; } = string.Empty;

  /// <summary>The name of the scenario currently running.</summary>
  public string CurrentScenarioName { get; private set; } = string.Empty;

  /// <summary>The scenario currently running, or <c>null</c> between scenarios.</summary>
  public ScenarioPlan? CurrentScenario { get; private set; }

  /// <summary>The feature file path the current scenario came from, or <c>null</c> when it has none.</summary>
  public string? CurrentSourcePath { get; private set; }

  /// <summary>The keyword and text of the step currently running, for a watcher to display.</summary>
  public string CurrentStepDisplay { get; private set; } = string.Empty;

  /// <summary>How many scenarios have passed so far in this run.</summary>
  public int PassedCount { get; private set; }

  /// <summary>How many scenarios have failed so far in this run.</summary>
  public int FailedCount { get; private set; }

  /// <summary>Whether the run is stopped waiting on <see cref="OnBreak"/> after a failed step.</summary>
  public bool IsPausedForBreak { get; private set; }

  /// <summary>Whether a human paused the run through <see cref="RequestPause"/>.</summary>
  public bool IsManuallyPaused { get; private set; }

  /// <summary>Whether a pause has been asked for but the run has not reached a safe point to honor it yet.</summary>
  public bool PauseRequested { get; private set; }

  /// <summary>Whether the run is stopped for either a break-on-failure or a manual pause.</summary>
  public bool IsPaused => IsPausedForBreak || IsManuallyPaused;

  /// <summary>Whether <see cref="RequestCancel"/> has been called for this run.</summary>
  public bool CancelRequested { get; private set; }

  /// <summary>Called when a step fails with break-on-failure armed. The run stays paused until the
  /// returned <see cref="Task"/> completes.</summary>
  // Fires when a step fails with break-on-failure armed; the run blocks on the Task.
  // The handler must wait via PickleDriver.WaitUntil or the main thread stops pumping.
  public Func<(string FeatureName, string ScenarioName, string? SourcePath, int ScenarioIndex, StepResult FailingStep), Task>? OnBreak { get; set; }

  /// <summary>Called on the main thread whenever the current step or pause state changes.</summary>
  // Fires on the main thread whenever the current step changes, so a watcher can
  // republish run state without polling live fields from another thread.
  public Action? OnProgress { get; set; }

  /// <summary>The step results collected so far in the scenario currently running.</summary>
  // Steps finished so far in the scenario currently running, so a watcher can show
  // per-step status before the scenario completes and produces a ScenarioResult.
  public IReadOnlyList<StepResult> CurrentStepResults => currentStepResults;

  /// <summary>Asks the run to stop after the current step, skipping the rest of the scenario and feature.</summary>
  public void RequestCancel() {
    CancelRequested = true;
  }

  /// <summary>Asks the run to pause once it reaches a safe point, unless it is already stopped or unattended.</summary>
  public void RequestPause() {
    if (!CancelRequested && !IsPaused && !AutorunState.IsAutorunning) {
      PauseRequested = true;
      OnProgress?.Invoke();
    }
  }

  /// <summary>Clears a pending pause request, letting a paused run continue.</summary>
  public void Resume() {
    PauseRequested = false;
  }

  /// <summary>
  /// Runs one step outside a scenario, for the console. The caller owns the context, so
  /// state set by one step is still there for the next one.
  /// </summary>
  /// <param name="ctx">The context to run the step against, shared across calls by the caller.</param>
  /// <param name="text">The step text to resolve and run, treated as a <c>When</c> step.</param>
  /// <returns>The step's result.</returns>
  public Task<StepResult> RunOneStep(PickleContext ctx, string text) {
    currentScenarioTags = new TagSet(Array.Empty<string>());
    return RunStep(ctx, new StepPlan("When", text, Array.Empty<IReadOnlyList<string>>(), null, 0));
  }

  /// <summary>The step class instances built so far, so a caller can collect state dumps.</summary>
  /// <returns>Each instantiated step class type, paired with its instance.</returns>
  public IReadOnlyList<KeyValuePair<Type, object>> ScenarioInstances() {
    return [.. scenarioInstanceCache];
  }

  /// <summary>Runs every scenario in a feature in order, skipping deselected, <c>@wip</c> or
  /// requirement-missing ones, and retrying a failed one per its <c>@retry:</c> tag.</summary>
  /// <param name="plan">The feature to run.</param>
  /// <param name="owningModName">The mod the feature belongs to, used to resolve its fixtures.</param>
  /// <param name="includeWip">Whether <c>@wip</c> scenarios run instead of being skipped.</param>
  /// <param name="onScenarioCompleted">Called with each scenario's result as soon as it finishes.</param>
  /// <param name="scenarioFilter">When given, a scenario this returns <c>false</c> for is skipped
  /// entirely and produces no result.</param>
  /// <returns>Every scenario's result, including skipped ones, in the order they ran.</returns>
  public async Task<List<ScenarioResult>> RunFeature(
      FeaturePlan plan,
      string owningModName,
      bool includeWip = false,
      Action<ScenarioResult>? onScenarioCompleted = null,
      Func<ScenarioPlan, bool>? scenarioFilter = null) {
    List<ScenarioResult> results = new();
    currentOwningMod = owningModName;
    CurrentFeatureName = plan.Name;
    Stopwatch featureTimer = Stopwatch.StartNew();

    int scenarioIndex = 0;
    foreach (ScenarioPlan scenario in plan.Scenarios) {
      await WaitWhilePaused();
      if (CancelRequested) {
        break;
      }

      // Deselected scenarios are not run and not reported at all - this is
      // distinct from @wip/@skip below, which still produce a Skipped result.
      if (scenarioFilter != null && !scenarioFilter(scenario)) {
        scenarioIndex++;
        continue;
      }

      // @requires:<mod> keeps a dlc scenario out of a run that has no dlc, reported as
      // skipped rather than failed.
      string? missingMod = RunOutcomes.MissingRequirement(scenario.Tags, wanted => HostRegistry.TryGet(out IModList? _) && ModLookup.IsLoaded(wanted));
      if (missingMod != null) {
        Log.InfoTo(PickleLog.Channel, "skipping '{Scenario}', '{MissingMod}' is not loaded", [scenario.Name, missingMod]);
      }

      if (missingMod != null || RunOutcomes.ShouldSkip(scenario.Tags, includeWip)) {
        ScenarioResult skipped = new ScenarioResult(
            scenario.Name,
            plan.Name,
            scenario.Tags,
            ScenarioOutcome.Skipped,
            new List<StepResult>(),
            0);
        results.Add(skipped);
        onScenarioCompleted?.Invoke(skipped);
        scenarioIndex++;
        continue;
      }

      ScenarioResult result = await RunWithRetries(scenario, plan.Name, plan.SourcePath, scenarioIndex);
      CurrentScenario = null;
      results.Add(result);
      onScenarioCompleted?.Invoke(result);
      LogScenarioProgress(result);

      if (result.Outcome == ScenarioOutcome.Passed) {
        PassedCount++;
      } else if (result.Outcome == ScenarioOutcome.Failed) {
        FailedCount++;
      }

      scenarioIndex++;
    }

    featureTimer.Stop();

    int passedCount = results.Count(r => r.Outcome == ScenarioOutcome.Passed);
    int failedCount = results.Count(r => r.Outcome == ScenarioOutcome.Failed);
    int skippedCount = results.Count(r => r.Outcome == ScenarioOutcome.Skipped);

    Log.InfoTo(PickleLog.Channel,
        "run finished: {Passed} passed, {Failed} failed, {Skipped} skipped",
        [passedCount, failedCount, skippedCount]);

    return results;
  }

  // A headless run is silent for as long as it takes without this, so a watcher cannot
  // tell a slow scenario from a hung one.
  private static void LogScenarioProgress(ScenarioResult result) {
    string outcome = result.Outcome switch {
      ScenarioOutcome.Passed => "passed",
      ScenarioOutcome.Failed => "FAILED",
      _ => "skipped",
    };

    string attempts = result.Attempts > 1 ? $" (attempt {result.Attempts})" : string.Empty;

    Log.InfoTo(PickleLog.Channel,
        "{Outcome} in {DurationMs}ms{Attempts}: {Feature}: {Scenario}",
        [
            outcome,
            result.DurationMs.ToString("F0", CultureInfo.InvariantCulture),
            attempts,
            result.FeatureName,
            result.ScenarioName,
        ]);
  }

  private static Task InvokeDelegateBinding(PickleContext ctx, Delegate @delegate, IReadOnlyList<object?> args) {
    List<object?> allArgs = [ctx, .. args];
    object? result = @delegate.DynamicInvoke([.. allArgs]);

    if (result is Task task) {
      return task;
    }

    return Task.CompletedTask;
  }

  // Null when the scenario drove no ticks, which a main-menu scenario never does. Zero
  // would read as the fastest scenario in the run rather than as an unmeasured one.
  private static (int Ticks, double MeanMs, double MaxMs)? CurrentTickCost() {
    TickCostWindow window = TickCostSampler.Window(TickCostSampler.Count);
    return window.Count == 0 ? null : (window.Count, window.MeanMs, window.MaxMs);
  }

  private static List<(string Name, string Content)> BuildAttachmentsWithScreenshot(
      PickleContext ctx, string? screenshotPath) {
    List<(string Name, string Content)> attachmentsWithScreenshot = [.. ctx.Attachments];

    if (screenshotPath is { Length: > 0 }) {
      attachmentsWithScreenshot.Add(("screenshot", screenshotPath));
    }

    return attachmentsWithScreenshot;
  }

  // Undefined and ambiguous beat a plain failure, because a missing step definition is
  // the more useful thing to report.
  private static string BuildFailureMessage(List<StepResult> stepResults) {
    string? message = RunOutcomes.BuildUndefinedMessage(stepResults);
    if (!string.IsNullOrEmpty(message)) {
      return message;
    }

    message = RunOutcomes.BuildAmbiguousMessage(stepResults);
    if (!string.IsNullOrEmpty(message)) {
      return message;
    }

    return stepResults.FirstOrDefault(s => s.Status == StepStatus.Failed)?.FailureMessage ?? "Scenario failed";
  }

  private static void SkipRemainingSteps(ScenarioPlan scenario, List<StepResult> stepResults) {
    foreach (StepPlan remainingStep in scenario.Steps.Skip(stepResults.Count)) {
      stepResults.Add(new StepResult(remainingStep.Keyword, remainingStep.Text, StepStatus.Skipped, 0));
    }
  }

  private static void ResetHostAfterScenario() {
    if (HostRegistry.TryGet(out IGameInput? pendingInput)) {
      pendingInput!.CancelPending();
    }

    if (HostRegistry.TryGet(out IWindowGuard? windowGuard)) {
      windowGuard!.EndSuppression();
    }
  }

  private static Task SaveAndReloadStep(PickleContext ctx) {
    return HostRegistry.Get<ISaveGames>().SaveAndReload(RoundTripSaveName, keepSave: false, ctx.WaitScope);
  }

  private static Task SaveAndReloadAsStep(PickleContext ctx, string saveName) {
    return HostRegistry.Get<ISaveGames>().SaveAndReload(saveName, keepSave: true, ctx.WaitScope);
  }

  private static float? TimeoutFromTag(TagSet tags) {
    string? timeoutTag = tags.FirstOrDefault(t => t.StartsWith("@timeout:"));
    if (timeoutTag != null && float.TryParse(timeoutTag.Substring(9), out float parsedTimeout)) {
      return parsedTimeout;
    }

    return null;
  }

  private static async Task RoundTripStep(PickleContext ctx) {
    long mark = LogWatch.Mark;
    await HostRegistry.Get<ISaveGames>().SaveAndReload(RoundTripSaveName, keepSave: false, ctx.WaitScope);

    IReadOnlyList<string> errors = LogWatch.ErrorsSince(mark);
    ctx.Assert(
        errors.Count == 0,
        $"the save did not round trip; {errors.Count} error(s) logged: {string.Join(" | ", errors)}");
  }

  // A retry that reuses the world the failure left behind is not a retry. Clearing both
  // handles forces the next fixture step to do a real load even under @same-world.
  private async Task<ScenarioResult> RunWithRetries(
      ScenarioPlan scenario, string featureName, string? sourcePath, int scenarioIndex) {
    int attempts = (RunOutcomes.IntFromTag(scenario.Tags, "@retry:") ?? runRetries) + 1;
    List<(int Attempt, string? Message)> failed = [];
    ScenarioResult result = await RunScenario(scenario, featureName, sourcePath, scenarioIndex);

    for (int attempt = 2;
         attempt <= attempts && result.Outcome == ScenarioOutcome.Failed && !CancelRequested;
         attempt++) {
      failed.Add((attempt - 1, result.FailureMessage));
      Log.InfoTo(PickleLog.Channel,
          "retrying '{Scenario}', attempt {Attempt} of {Attempts}",
          [scenario.Name, attempt, attempts]);

      currentLoadedFixture = null;
      currentLoadedQuickstart = null;
      result = await RunScenario(scenario, featureName, sourcePath, scenarioIndex);
    }

    result.Attempts = failed.Count + 1;
    result.FailedAttempts = failed;
    return result;
  }

  private async Task<ScenarioResult> RunScenario(ScenarioPlan scenario, string featureName, string? sourcePath, int scenarioIndex) {
    Stopwatch scenarioTimer = Stopwatch.StartNew();
    Watchdog.BeginScenario(featureName, scenario.Name, TimeoutFromTag(scenario.Tags));
    PickleContext ctx = new PickleContext();
    currentScenarioTags = scenario.Tags;
    CurrentScenarioName = scenario.Name;
    CurrentScenario = scenario;
    CurrentSourcePath = sourcePath;
    scenarioInstanceCache.Clear();

    int scenarioSeed = RunOutcomes.IntFromTag(scenario.Tags, "@seed:") ?? runSeed;

    ctx.ScenarioSeed = scenarioSeed;

    List<StepResult> stepResults = new();
    currentStepResults = stepResults;
    CurrentStepDisplay = string.Empty;
    OnProgress?.Invoke();
    FilmstripRecorder? film = null;
    PickleRunMode.Mode modeBeforeScenario = PickleRunMode.Current;

    try {
      LogWatch.Arm();
      TickCostSampler.Reset();

      await LoadQuickstartIfTagged(ctx, scenario.Tags);
      await RunBeforeHooks(ctx, scenario.Tags);

      // fast mode drives sixty ticks a frame and films almost nothing, so @watch trades
      // run time for a real recording.
      if (scenario.Tags.Contains(WatchTag)) {
        PickleRunMode.Current = PickleRunMode.Mode.Watch;
      }

      film = scenario.Tags.Contains(FilmstripRecorder.Tag)
          ? new FilmstripRecorder(ctx, featureName, scenario.Name)
          : null;
      film?.Start();

      foreach (StepPlan step in scenario.Steps) {
        await WaitWhilePaused();
        if (CancelRequested) {
          SkipRemainingSteps(scenario, stepResults);
          break;
        }

        StepResult stepResult = await RunStep(ctx, step);
        stepResults.Add(stepResult);
        OnProgress?.Invoke();

        if (RunOutcomes.EndsScenario(stepResult.Status)) {
          await MaybeBreakOnFailure(featureName, scenario.Name, sourcePath, scenarioIndex, stepResult);
          SkipRemainingSteps(scenario, stepResults);
          break;
        }

        if (LogWatch.Armed && LogWatch.ErrorCount > 0 && !scenario.Tags.Contains("@allow-errors")) {
          return await FailOnLoggedError(ctx, scenario, featureName, stepResults, scenarioTimer);
        }
      }

      int errorsBeforeHooks = LogWatch.ErrorCount;
      await RunAfterHooks(ctx, scenario.Tags);

      // Reported, not failed. The gate check lives in the step loop, which has already
      // exited, and @allow-errors is scenario-wide, so failing here would push people to
      // tag the whole scenario and lose the check on its steps too.
      if (LogWatch.ErrorCount > errorsBeforeHooks) {
        Log.WarnTo(PickleLog.Channel,
            "{Count} error(s) logged by after hooks in '{Scenario}'; the scenario is not failed for them",
            [LogWatch.ErrorCount - errorsBeforeHooks, scenario.Name]);
      }

      scenarioTimer.Stop();

      ScenarioOutcome outcome = RunOutcomes.OutcomeFromSteps(stepResults);
      string? failureMsg = null;

      if (outcome == ScenarioOutcome.Failed) {
        failureMsg = BuildFailureMessage(stepResults);

        int failingStepIndex = stepResults.FindIndex(s => s.Status == StepStatus.Failed) + 1;
        (string? screenshotPath, List<(string Source, string Content)> stateDumps) =
            await CaptureEvidence(featureName, scenario.Name, failingStepIndex);

        List<(string Name, string Content)> attachmentsWithScreenshot = BuildAttachmentsWithScreenshot(ctx, screenshotPath);

        return new ScenarioResult(
            scenario.Name,
            featureName,
            scenario.Tags,
            outcome,
            stepResults,
            scenarioTimer.ElapsedMilliseconds) {
          TickCost = CurrentTickCost(),
          FailureMessage = failureMsg,
          LogTail = LogWatch.ErrorsSinceArmed,
          Attachments = attachmentsWithScreenshot,
          StateDumps = stateDumps,
        };
      }

      return new ScenarioResult(
          scenario.Name,
          featureName,
          scenario.Tags,
          outcome,
          stepResults,
          scenarioTimer.ElapsedMilliseconds) {
        TickCost = CurrentTickCost(),
        FailureMessage = failureMsg,
        LogTail = LogWatch.ErrorsSinceArmed,
        Attachments = ctx.Attachments,
      };
    } catch (Exception ex) {
      scenarioTimer.Stop();

      int failingStepIndex = stepResults.Count + 1;
      (string? screenshotPath, List<(string Source, string Content)> stateDumps) =
          await CaptureEvidence(featureName, scenario.Name, failingStepIndex);

      foreach (StepPlan remainingStep in scenario.Steps.Skip(stepResults.Count)) {
        stepResults.Add(new StepResult(remainingStep.Keyword, remainingStep.Text, StepStatus.Skipped, 0));
      }

      List<(string Name, string Content)> attachmentsWithScreenshot = BuildAttachmentsWithScreenshot(ctx, screenshotPath);

      return new ScenarioResult(
          scenario.Name,
          featureName,
          scenario.Tags,
          ScenarioOutcome.Failed,
          stepResults,
          scenarioTimer.ElapsedMilliseconds) {
        TickCost = CurrentTickCost(),
        FailureMessage = ex.Message,
        LogTail = LogWatch.ErrorsSinceArmed,
        Attachments = attachmentsWithScreenshot,
        StateDumps = stateDumps,
      };
    } finally {
      film?.Finish();
      PickleRunMode.Current = modeBeforeScenario;
      ResetHostAfterScenario();
      LogWatch.Disarm();
      Watchdog.EndScenario();
    }
  }

  private async Task<StepResult> RunStep(PickleContext ctx, StepPlan stepPlan) {
    Stopwatch stepTimer = Stopwatch.StartNew();
    string stepDisplay = $"{stepPlan.Keyword.Trim()} {stepPlan.Text}";
    CurrentStepDisplay = stepDisplay;
    Watchdog.Heartbeat(stepDisplay);
    OnProgress?.Invoke();

    try {
      StepResolution resolution = stepTable.Resolve(stepPlan.Text);

      if (resolution is UndefinedStep undefinedStep) {
        stepTimer.Stop();
        return new StepResult(
            stepPlan.Keyword,
            stepPlan.Text,
            StepStatus.Undefined,
            stepTimer.ElapsedMilliseconds,
            undefinedStep.Skeleton);
      }

      if (resolution is AmbiguousStep ambiguousStep) {
        string sourcesList = string.Join(", ", ambiguousStep.Matches.Select(m => m.Source));
        stepTimer.Stop();
        return new StepResult(
            stepPlan.Keyword,
            stepPlan.Text,
            StepStatus.Ambiguous,
            stepTimer.ElapsedMilliseconds,
            $"Multiple matches found: {sourcesList}");
      }

      if (resolution is MatchedStep matchedStep) {
        StepDefinition definition = matchedStep.Definition;
        object? binding = definition.Binding;

        float timeout = ResolveStepTimeout(definition);

        object stepScope = new object();
        ctx.WaitScope = stepScope;
        Task stepTask;

        if (binding is MethodInfo method) {
          stepTask = InvokeMethodBinding(ctx, method, matchedStep.Args);
        } else if (binding is Delegate @delegate) {
          stepTask = InvokeDelegateBinding(ctx, @delegate, matchedStep.Args);
        } else {
          stepTimer.Stop();
          return new StepResult(
              stepPlan.Keyword,
              stepPlan.Text,
              StepStatus.Failed,
              stepTimer.ElapsedMilliseconds,
              "Invalid step binding") { ArgumentSpans = matchedStep.ArgumentSpans };
        }

        try {
          await driver.WaitUntil(() => stepTask.IsCompleted, timeout, stepScope);
        } catch (TimeoutException) {
          string timeoutMessage = $"Step '{stepPlan.Keyword.Trim()} {stepPlan.Text}' timed out after {timeout}s";
          driver.FaultScope(stepScope, new TimeoutException(timeoutMessage));
          stepTimer.Stop();
          return new StepResult(
              stepPlan.Keyword,
              stepPlan.Text,
              StepStatus.Failed,
              stepTimer.ElapsedMilliseconds,
              timeoutMessage) { ArgumentSpans = matchedStep.ArgumentSpans };
        }

        if (stepTask.IsFaulted) {
          Exception? ex = stepTask.Exception?.InnerException ?? stepTask.Exception;
          stepTimer.Stop();
          return new StepResult(
              stepPlan.Keyword,
              stepPlan.Text,
              StepStatus.Failed,
              stepTimer.ElapsedMilliseconds,
              ex?.Message ?? "Step execution failed") { ArgumentSpans = matchedStep.ArgumentSpans };
        }

        stepTimer.Stop();
        return new StepResult(
            stepPlan.Keyword,
            stepPlan.Text,
            StepStatus.Passed,
            stepTimer.ElapsedMilliseconds) { ArgumentSpans = matchedStep.ArgumentSpans };
      }

      stepTimer.Stop();
      return new StepResult(
          stepPlan.Keyword,
          stepPlan.Text,
          StepStatus.Failed,
          stepTimer.ElapsedMilliseconds,
          "Unknown step resolution");
    } catch (Exception ex) {
      stepTimer.Stop();
      return new StepResult(
          stepPlan.Keyword,
          stepPlan.Text,
          StepStatus.Failed,
          stepTimer.ElapsedMilliseconds,
          ex.Message);
    }
  }

  private Task InvokeMethodBinding(PickleContext ctx, MethodInfo method, IReadOnlyList<object?> args) {
    Type declaringType = method.DeclaringType!;
    object? instance = null;

    if (!method.IsStatic && !scenarioInstanceCache.TryGetValue(declaringType, out instance)) {
      instance = Activator.CreateInstance(declaringType)!;
      scenarioInstanceCache[declaringType] = instance;
    }

    List<object?> allArgs = new() { ctx };
    allArgs.AddRange(args);

    object? result;
    try {
      result = method.Invoke(instance, [.. allArgs]);
    } catch (TargetInvocationException invocationEx) when (invocationEx.InnerException != null) {
      // Reflection wraps whatever the step threw, so without unwrapping every failed
      // assert reads "Exception has been thrown by the target of an invocation".
      ExceptionDispatchInfo.Capture(invocationEx.InnerException).Throw();
      throw;
    }

    if (result is Task task) {
      return task;
    }

    return Task.CompletedTask;
  }

  private async Task RunBeforeHooks(PickleContext ctx, TagSet tags) {
    foreach (Type stepsType in stepsTypes) {
      MethodInfo[] methods = stepsType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

      foreach (MethodInfo method in methods) {
        BeforeScenarioAttribute? beforeAttr = method.GetCustomAttribute<BeforeScenarioAttribute>();
        if (beforeAttr != null && (beforeAttr.Tag == null || tags.Contains(beforeAttr.Tag))) {
          await InvokeHook(ctx, stepsType, method);
        }
      }
    }
  }

  private async Task RunAfterHooks(PickleContext ctx, TagSet tags) {
    foreach (Type stepsType in stepsTypes) {
      MethodInfo[] methods = stepsType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);

      foreach (MethodInfo method in methods) {
        AfterScenarioAttribute? afterAttr = method.GetCustomAttribute<AfterScenarioAttribute>();
        if (afterAttr != null && (afterAttr.Tag == null || tags.Contains(afterAttr.Tag))) {
          await InvokeHook(ctx, stepsType, method);
        }
      }
    }
  }

  private async Task InvokeHook(PickleContext ctx, Type stepsType, MethodInfo method) {
    object? instance = null;

    if (!method.IsStatic && !scenarioInstanceCache.TryGetValue(stepsType, out instance)) {
      instance = Activator.CreateInstance(stepsType)!;
      scenarioInstanceCache[stepsType] = instance;
    }

    ParameterInfo[] parameters = method.GetParameters();
    object?[] hookArgs = [];

    if (parameters.Length > 0 && parameters[0].ParameterType == typeof(PickleContext)) {
      hookArgs = [ctx];
    }

    object? result = method.Invoke(instance, hookArgs);

    if (result is Task task) {
      await task;
    }
  }

  private void RegisterBuiltInEngineSteps() {
    AddEngineStep(
        "the save {string} is loaded",
        StepKind.Given,
        [typeof(string)],
        new Func<PickleContext, string, Task>(LoadFixtureStep));

    AddEngineStep(
        "the save file {string} is loaded",
        StepKind.Given,
        [typeof(string)],
        new Func<PickleContext, string, Task>(LoadSaveFileStep));

    AddEngineStep(
        "I record the save {string} for the mod {string}",
        StepKind.When,
        [typeof(string), typeof(string)],
        new Func<PickleContext, string, string, Task>(RecordSaveStep));

    AddEngineStep(
        "I save and reload",
        StepKind.When,
        [],
        new Func<PickleContext, Task>(SaveAndReloadStep));

    AddEngineStep(
        "I save and reload as {string}",
        StepKind.When,
        [typeof(string)],
        new Func<PickleContext, string, Task>(SaveAndReloadAsStep));

    AddEngineStep(
        "the save round trips",
        StepKind.Then,
        [],
        new Func<PickleContext, Task>(RoundTripStep));
  }

  private void AddEngineStep(string pattern, StepKind kind, List<Type> parameterTypes, Delegate binding) {
    stepTable.Add(new StepDefinition(
        pattern,
        kind,
        "Pickle engine",
        parameterTypes,
        binding,
        FixtureStepTimeoutSeconds));
  }

  // The tag builds the world before any step runs, so the scenario reads as if the state
  // was already there. @same-world skips a rebuild the way a repeated fixture load does.
  private async Task LoadQuickstartIfTagged(PickleContext ctx, TagSet tags) {
    string? name = QuickstartTag.NameIn(tags);
    if (name == null || (tags.Contains("@same-world") && currentLoadedQuickstart == name)) {
      return;
    }

    await HostRegistry.Get<ISaveGames>().StartQuickstart(name, ctx.WaitScope);

    currentLoadedQuickstart = name;
    currentLoadedFixture = null;
    LogWatch.ArmAfterLoad();
  }

  private async Task LoadFixtureStep(PickleContext ctx, string fixtureName) {
    if (currentScenarioTags.Contains("@same-world") && currentLoadedFixture == fixtureName) {
      return;
    }

    FixtureResolution resolution = FixtureResolver.Resolve(fixtureName, currentOwningMod, suites);

    if (resolution.Error != null) {
      throw new InvalidOperationException(resolution.Error.Message);
    }

    await HostRegistry.Get<ISaveGames>().LoadSave(resolution.Fixture!.FullPath, ctx.WaitScope);

    currentLoadedFixture = fixtureName;
    currentLoadedQuickstart = null;
    LogWatch.ArmAfterLoad();
  }

  private Task RecordSaveStep(PickleContext ctx, string fixtureName, string modName) {
    int? index = ModLookup.IndexOf(modName);
    string? mod = index == null ? null : HostRegistry.Get<IModList>().RunningMods[index.Value].Name;
    DiscoveredSuite? suite = mod == null
        ? null
        : suites.FirstOrDefault(s => string.Equals(s.ModName, mod, StringComparison.OrdinalIgnoreCase));

    if (suite == null) {
      string loaded = suites.Count == 0 ? "none" : string.Join(", ", suites.Select(s => s.ModName));
      string why = mod == null ? "is not loaded" : "has no Pickle suite";
      throw new InvalidOperationException($"the mod '{modName}' {why}. mods with a suite: {loaded}");
    }

    if (!HostRegistry.Get<IGameState>().IsInPlay) {
      throw new InvalidOperationException($"no game is running to record as '{fixtureName}'. load a save or a quickstart first");
    }

    string target = FixtureCatalog.PathForName(suite.RecordDir, fixtureName);
    if (!HostRegistry.Get<ISaveGames>().SaveGame(target, overwrite: true)) {
      throw new InvalidOperationException($"the save '{fixtureName}' was not written to {target}; the error is in the log above");
    }

    Log.InfoTo(PickleLog.Channel, "recorded the save {Name} to {Path}", [fixtureName, target]);
    suites = SuiteScanner.DiscoverSuites();
    return Task.CompletedTask;
  }

  private async Task LoadSaveFileStep(PickleContext ctx, string reference) {
    string resolved = SaveFilePath.Resolve(reference, HostRegistry.Get<IGameState>().SavesFolder);

    if (resolved.Length == 0) {
      throw new InvalidOperationException("no save file was named");
    }

    if (!File.Exists(resolved)) {
      throw new InvalidOperationException(
          $"no save file at '{resolved}'. save one first with 'I save and reload as \"<name>\"'");
    }

    await HostRegistry.Get<ISaveGames>().LoadSave(resolved, ctx.WaitScope);

    currentLoadedFixture = null;
    currentLoadedQuickstart = null;
    LogWatch.ArmAfterLoad();
  }

  private async Task<(string? ScreenshotPath, List<(string Source, string Content)> StateDumps)> CaptureEvidence(
      string featureName, string scenarioName, int stepIndex) {
    string? screenshotPath = null;
    List<(string Source, string Content)> stateDumps = [];

    try {
      if (HostRegistry.TryGet<IScreenCapture>(out _)) {
        screenshotPath = ScreenshotCapture.BuildScreenshotPath(featureName, scenarioName, stepIndex);
        await ScreenshotCapture.CaptureToFile(screenshotPath);
      }

      List<KeyValuePair<Type, object>> instances = [.. scenarioInstanceCache];
      stateDumps = StateDumpCollector.Collect(instances);
    } catch (Exception ex) {
      Log.WarnTo(PickleLog.Channel, ex, "error capturing evidence");
    }

    return (screenshotPath, stateDumps);
  }

  private float ResolveStepTimeout(StepDefinition definition) {
    if (definition.TimeoutSeconds.HasValue) {
      return definition.TimeoutSeconds.Value;
    }

    return TimeoutFromTag(currentScenarioTags) ?? 5f;
  }

  // An error logged mid-scenario ends it the same way a failed assertion does: capture
  // evidence, mark the rest skipped, still run the after hooks.
  private async Task<ScenarioResult> FailOnLoggedError(
      PickleContext ctx,
      ScenarioPlan scenario,
      string featureName,
      List<StepResult> stepResults,
      Stopwatch scenarioTimer) {
    IReadOnlyList<string> errorLog = LogWatch.ErrorsSinceArmed;
    string errorMsg = errorLog.Count > 0 ? errorLog[0] : "unknown error";
    scenarioTimer.Stop();

    (string? screenshotPath, List<(string Source, string Content)> stateDumps) =
        await CaptureEvidence(featureName, scenario.Name, stepResults.Count + 1);

    foreach (StepPlan remainingStep in scenario.Steps.Skip(stepResults.Count)) {
      stepResults.Add(new StepResult(remainingStep.Keyword, remainingStep.Text, StepStatus.Skipped, 0));
    }

    await RunAfterHooks(ctx, scenario.Tags);

    return new ScenarioResult(
        scenario.Name,
        featureName,
        scenario.Tags,
        ScenarioOutcome.Failed,
        stepResults,
        scenarioTimer.ElapsedMilliseconds) {
      TickCost = CurrentTickCost(),
      FailureMessage = $"Log.Error during scenario: {errorMsg}",
      LogTail = LogWatch.ErrorsSinceArmed,
      Attachments = BuildAttachmentsWithScreenshot(ctx, screenshotPath),
      StateDumps = stateDumps,
    };
  }

  private async Task WaitWhilePaused() {
    if (!PauseRequested || CancelRequested) {
      return;
    }

    IsManuallyPaused = true;
    OnProgress?.Invoke();
    try {
      await driver.WaitUntil(() => !PauseRequested || CancelRequested, float.PositiveInfinity);
    } finally {
      IsManuallyPaused = false;
      PauseRequested = false;
      OnProgress?.Invoke();
    }
  }

  // Only a real failure pauses, and only when a human is watching. An autorun has
  // nobody to resume it, so it would hang until the watchdog kills the process.
  private async Task MaybeBreakOnFailure(
      string featureName, string scenarioName, string? sourcePath, int scenarioIndex, StepResult stepResult) {
    if (stepResult.Status != StepStatus.Failed || !BreakOnFailureState.Enabled ||
        AutorunState.IsAutorunning || OnBreak == null) {
      return;
    }

    IsPausedForBreak = true;
    OnProgress?.Invoke();
    try {
      await OnBreak((featureName, scenarioName, sourcePath, scenarioIndex, stepResult));
    } finally {
      IsPausedForBreak = false;
      OnProgress?.Invoke();
    }
  }
}
