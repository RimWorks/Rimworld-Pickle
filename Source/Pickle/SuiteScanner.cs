using System.Collections.Generic;
using System.Linq;
using RimWorks.Pickle.Core.Discovery;
using RimWorks.Pickle.Fixtures;
using RimWorks.Pickle.Hosting;
using Log = RimWorks.RimLogging.Log;

namespace RimWorks.Pickle;

/// <summary>Finds which loaded mods ship a Pickle suite and logs what each one found.</summary>
public static class SuiteScanner {
  /// <summary>Probes each load folder of every running mod for a <c>Pickle</c> folder and resolves
  /// the suite layout for the mods that have one.</summary>
  /// <returns>One entry per mod that ships a suite.</returns>
  public static List<DiscoveredSuite> DiscoverSuites() {
    List<DiscoveredSuite> suites = [];

    if (!HostRegistry.TryGet(out IModList? modList)) {
      Log.WarnTo(PickleLog.Channel, "the host provides no list of running mods, so no suites were found");
      return suites;
    }

    foreach (RunningMod mod in modList!.RunningMods) {
      // Resolve only for a mod that ships a suite: the probe writes to test writability, and
      // every other mod would get an empty Pickle/Fixtures/ it never asked for.
      List<string> pickleDirs = SuiteLayout.FromLoadFolders(mod.RootDir, mod.LoadFolders).PickleDirs();
      if (pickleDirs.Count == 0) {
        continue;
      }

      SuiteLayout layout = SuiteLayout.FromLoadFolders(
          mod.RootDir, mod.LoadFolders, FixtureDirectoryResolver.Resolve(pickleDirs[0]));
      DiscoveredSuite? suite = SuiteProbe.Probe(mod.Name, layout);

      if (suite != null) {
        suites.Add(suite);
      }
    }

    return suites;
  }

  /// <summary>Logs a summary line per suite, plus a warning for every fixture a stale recording shadows.</summary>
  /// <param name="suites">The suites returned by <see cref="DiscoverSuites"/>.</param>
  public static void LogSuites(List<DiscoveredSuite> suites) {
    foreach (DiscoveredSuite suite in suites) {
      string featureList = string.Join(", ", suite.FeatureFiles.Select(suite.FeatureLabel));
      string featureCount = suite.FeatureFiles.Count == 1 ? "1 feature" : $"{suite.FeatureFiles.Count} features";
      int fixtureCount = suite.FixtureFiles.Count;
      int stepsCount = suite.StepsDlls.Count;

      Log.InfoTo(PickleLog.Channel,
          "suite {ModName}: {FeatureCount} [{FeatureList}] {FixtureCount} fixture(s) {StepsCount} steps dll(s)",
          [suite.ModName, featureCount, featureList, fixtureCount, stepsCount]);

      foreach (string shadow in suite.ShadowedFixtures) {
        Log.WarnTo(PickleLog.Channel, "{ModName} fixture {Shadow} shadows the committed copy", [suite.ModName, shadow]);
      }
    }
  }
}
