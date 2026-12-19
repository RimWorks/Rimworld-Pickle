using System.Threading.Tasks;
using Verse;

namespace RimWorks.Pickle.Runtime;

/// <summary>Fixture steps for <c>widget-capture.feature</c>, built on <see cref="WidgetTestWindow"/>.</summary>
[PickleSteps]
public class WidgetTestSteps {
  private WidgetTestWindow? window;

  /// <summary>Opens <see cref="WidgetTestWindow"/> with its checkbox unticked.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <returns>A task that completes once the window has drawn.</returns>
  [When("the widget test window opens")]
  public async Task OpenWindow(PickleContext ctx) {
    WidgetTestWindow.Ticked = false;
    window = new WidgetTestWindow();
    Find.WindowStack.Add(window);
    await ctx.WaitFrames(2);
  }

  /// <summary>Shows whether a click step reached <c>Widgets.ButtonInvisibleDraggable</c>: one click
  /// ticks the box, a second clears it.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="state"><c>ticked</c> or <c>clear</c>.</param>
  [Then("the widget test checkbox is {word}")]
  public void AssertState(PickleContext ctx, string state) {
    ctx.Require(state is "ticked" or "clear", $"'{state}' is not a checkbox state; use ticked or clear");
    string actual = WidgetTestWindow.Ticked ? "ticked" : "clear";
    ctx.Assert(actual == state, $"the widget test checkbox should be {state}, and it is {actual}");
  }

  /// <summary>Takes the window off the stack, so a failed scenario cannot leave it over the next one.</summary>
  [AfterScenario]
  public void CloseWindow() {
    if (window != null) {
      Find.WindowStack.TryRemove(window, doCloseSound: false);
      window = null;
    }
  }
}
