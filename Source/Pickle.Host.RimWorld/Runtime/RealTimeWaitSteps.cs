using System.Diagnostics;
using System.Threading.Tasks;

namespace RimWorks.Pickle.Runtime;

/// <summary>Spends wall-clock time inside one step, so a scenario can outlast the watchdog's run default.</summary>
[PickleSteps]
public static class RealTimeWaitSteps {
  private const float LongestWaitSeconds = 300f;

  /// <summary>Waits a number of real seconds, however fast the game ticks.</summary>
  /// <param name="ctx">The scenario's context, for assertions, requirements, and waits.</param>
  /// <param name="seconds">How many wall-clock seconds to wait.</param>
  /// <returns>A task that completes once the seconds have passed.</returns>
  [When("I wait {int} seconds of real time", TimeoutSeconds = LongestWaitSeconds + 5f)]
  public static async Task WaitRealSeconds(PickleContext ctx, int seconds) {
    ctx.Require(seconds > 0 && seconds <= LongestWaitSeconds, $"{seconds} is not between 1 and {LongestWaitSeconds} seconds");
    Stopwatch clock = Stopwatch.StartNew();
    await ctx.WaitUntil(() => clock.Elapsed.TotalSeconds >= seconds, seconds + 1f);
  }
}
