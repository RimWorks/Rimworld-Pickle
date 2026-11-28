using RimWorks.Pickle.Hosting;

namespace RimWorks.Pickle.Runtime;

/// <summary>Holds back the host's report of a written screenshot, so a scenario can check a screenshot wait ends after it.</summary>
[PickleSteps]
public static class ScreenshotWaitSteps {
  private static IScreenCapture? host;
  private static LateScreenCapture? late;

  /// <summary>Makes the host report each screenshot as written some frames after its file is written, until the scenario ends.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="frames">How many frames late the report comes.</param>
  [Given("the host reports a screenshot as written {int} frames late")]
  public static void ReportLate(PickleContext ctx, int frames) {
    ctx.Assert(frames > 0, $"{frames} is not a number of frames to hold the report back");
    host ??= HostRegistry.Get<IScreenCapture>();
    late = new LateScreenCapture(host, frames);
    HostRegistry.Register<IScreenCapture>(late);
  }

  /// <summary>Checks the host's late report has come, so the screenshot step before it did not end early.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  [Then("the host has reported the screenshot as written")]
  public static void HasReported(PickleContext ctx) {
    ctx.Assert(late is { Reported: true }, "the screenshot step ended before the host reported the file as written");
  }

  /// <summary>Puts the host's own screen capture back.</summary>
  [AfterScenario]
  public static void Restore() {
    if (host == null) {
      return;
    }

    HostRegistry.Register(host);
    host = null;
    late = null;
  }
}
