using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorks.Pickle.Core.Fixtures;

namespace RimWorks.Pickle.Core.Discovery;

/// <summary>Walks a mod's Pickle folder and builds the <see cref="DiscoveredSuite"/> found there.</summary>
public static class SuiteProbe {
  /// <summary>Discovers a mod's suite, or <c>null</c> when it has no Pickle folder.</summary>
  /// <param name="modName">The mod the suite belongs to.</param>
  /// <param name="layout">The folders to look under.</param>
  /// <returns>The discovered suite, or <c>null</c> when <paramref name="layout"/> has no Pickle directory.</returns>
  public static DiscoveredSuite? Probe(string modName, SuiteLayout layout) {
    List<string> pickleDirs = layout.PickleDirs();

    if (pickleDirs.Count == 0) {
      return null;
    }

    Dictionary<string, string> featureLabels = [];
    foreach (string pickleDir in pickleDirs) {
      string prefix = LoadFolderPrefix(layout.ModRoot, Path.GetDirectoryName(pickleDir)!);
      foreach (string feature in FindFiles(Path.Combine(pickleDir, "Features"), "*.feature", SearchOption.AllDirectories)) {
        featureLabels[feature] = prefix + Path.GetFileName(feature);
      }
    }

    List<string> featureFiles = [.. featureLabels.Keys.OrderBy(f => f)];
    List<string> stepsDlls = FindFiles(layout.AssembliesDir, "*.dll", SearchOption.TopDirectoryOnly);

    List<string> fixtureDirs = [.. pickleDirs.Select(dir => Path.Combine(dir, "Fixtures"))];
    List<FixtureEntry> fixtures = FixtureCatalog.Read(fixtureDirs, layout.WritableFixturesDir);
    List<string> fixtureFiles = [.. fixtures.Where(f => !f.IsShadowed).Select(f => f.FullPath)];
    List<string> shadowed = [.. fixtures
        .Where(f => f.IsRecorded && f.ShadowedPath != null)
        .Select(f => $"{f.Name}: using {f.FullPath}, ignoring {f.ShadowedPath}")];

    return new DiscoveredSuite(
        modName,
        layout.FixturesDir,
        layout.WritableFixturesDir,
        featureFiles,
        fixtureFiles,
        shadowed,
        stepsDlls) {
      FixtureDirs = fixtureDirs,
      FeatureLabels = featureLabels,
    };
  }

  private static string LoadFolderPrefix(string modRoot, string loadFolder) {
    string root = modRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    string folder = loadFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    if (folder == root) {
      return string.Empty;
    }

    string relative = folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
        ? folder.Substring(root.Length + 1)
        : folder;
    return relative + "/";
  }

  private static List<string> FindFiles(string directory, string pattern, SearchOption option) {
    if (!Directory.Exists(directory)) {
      return [];
    }

    return [.. Directory.GetFiles(directory, pattern, option).OrderBy(f => f)];
  }
}
