using System.Linq;
using System.Threading.Tasks;
using RimWorks.Pickle.UI;
using Verse;

namespace RimWorks.Pickle.Runtime;

/// <summary>Opens Pickle's own windows, so a scenario can click a control that is off in one.</summary>
[PickleSteps]
public class DisabledControlSteps {
  /// <summary>Opens the Fixtures window on its own, with the runner window closed.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <returns>A task that completes once the window has drawn.</returns>
  [When("the fixtures window opens")]
  public async Task OpenFixturesWindow(PickleContext ctx) {
    Find.WindowStack.TryRemove(RunnerWindow.Instance, doCloseSound: false);
    Find.WindowStack.Add(new FixtureManagerDialog());
    await ctx.WaitFrames(2);
  }

  /// <summary>Hands the next scenario a stack with no fixtures window on it, passed or failed.</summary>
  [AfterScenario]
  public void CloseFixtureWindows() {
    if (Find.WindowStack == null) {
      return;
    }

    foreach (Window window in Find.WindowStack.Windows.Where(w => w is FixtureManagerDialog or SaveFixtureDialog).ToList()) {
      Find.WindowStack.TryRemove(window, doCloseSound: false);
    }
  }
}
