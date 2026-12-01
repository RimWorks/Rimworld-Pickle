using System;
using System.Collections.Generic;
using System.IO;
using RimWorks.Pickle.Autorun;
using RimWorks.Pickle.Hosting;
using Log = RimWorks.RimLogging.Log;

namespace RimWorks.Pickle.Fixtures;

/// <summary>
/// Picks the root a recorded fixture is written under. A Workshop install and a Docker
/// container both mount the mod folder read-only, so a fixture cannot always be written
/// where it will eventually be committed.
/// </summary>
public static class FixtureDirectoryResolver {
  private const string ArgName = "-pickle-fixtures-dir";

  private static readonly Dictionary<string, string?> ByPickleDir = new(StringComparer.Ordinal);

  /// <summary>
  /// Null when the mod's Pickle folder is writable, which leaves the committed layout alone.
  /// </summary>
  /// <param name="pickleDir">The Pickle folder a recorded fixture goes into. Probed and cached per folder.</param>
  /// <returns>The writable root, or null to write into the mod's own Pickle/Fixtures/.</returns>
  public static string? Resolve(string pickleDir) {
    if (ByPickleDir.TryGetValue(pickleDir, out string? cached)) {
      return cached;
    }

    string? answer = Compute(pickleDir);
    ByPickleDir[pickleDir] = answer;
    return answer;
  }

  private static string? Compute(string pickleDir) {
    if (CommandLineFlags.TryGet(ArgName, out string explicitDir) && !string.IsNullOrEmpty(explicitDir)) {
      return explicitDir;
    }

    if (IsWritable(pickleDir)) {
      return null;
    }

    string fallback;
    try {
      fallback = Path.Combine(HostRegistry.Get<IGameState>().SaveDataFolder, "PickleFixtures");
    } catch (Exception) {
      fallback = Path.Combine(Directory.GetCurrentDirectory(), "pickle-fixtures");
    }

    Log.WarnTo(PickleLog.Channel,
        "{PickleDir} is not writable, so its recorded fixtures go to {Fallback}. " +
        "Copy one into its Fixtures/ and commit it when you are happy with it.",
        [pickleDir, fallback]);

    return fallback;
  }

  /// <summary>Writes a probe file into the mod's Pickle/ rather than creating Fixtures/, so a
  /// mod that ships only features does not get an empty directory it never asked for.</summary>
  private static bool IsWritable(string dir) {
    if (!Directory.Exists(dir)) {
      return false;
    }

    try {
      string probe = Path.Combine(dir, $".pickle-write-probe-{Guid.NewGuid():N}");
      File.WriteAllText(probe, string.Empty);
      File.Delete(probe);
      return true;
    } catch {
      return false;
    }
  }
}
