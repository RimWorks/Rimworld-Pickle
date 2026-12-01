using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RimWorks.Pickle.Core.Fixtures;

/// <summary>
/// Every fixture a suite can see, from each load folder and the writable directory. Each copy of
/// a clashing name is listed, so the fixture manager can show the losers rather than only mention them.
/// </summary>
public static class FixtureCatalog {
  /// <summary>Builds the path a fixture named <paramref name="name"/> would be saved or read at.</summary>
  /// <param name="directory">The fixture directory to build the path under.</param>
  /// <param name="name">The fixture name, with no path separators or extension.</param>
  /// <returns>The path to the file for this name, ending in <see cref="SaveFilePath.Extension"/>.</returns>
  public static string PathForName(string directory, string name) {
    if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name == "." || name == ".."
        || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(['/', '\\', ':']) >= 0) {
      throw new ArgumentException("Enter a fixture name without path separators.", nameof(name));
    }

    return Path.Combine(directory, name + SaveFilePath.Extension);
  }

  /// <summary>Lists every fixture in both directories, including a shadowed copy alongside its winner.</summary>
  /// <param name="committedDir">The directory of fixtures committed with the mod.</param>
  /// <param name="writableDir">The directory Save fixture writes to. Same as <paramref name="committedDir"/> disables shadowing.</param>
  /// <returns>Every fixture found, ordered by full path.</returns>
  public static List<FixtureEntry> Read(string committedDir, string writableDir) {
    return Read([committedDir], writableDir);
  }

  /// <summary>Lists every fixture across a mod's load folders and its writable directory, hidden copies included.</summary>
  /// <param name="committedDirs">Each load folder's fixture directory, highest priority first.</param>
  /// <param name="writableDir">The directory Save fixture writes to. When it is one of <paramref name="committedDirs"/> it gets no priority of its own.</param>
  /// <returns>Every fixture found, ordered by full path. A recorded copy wins over every committed one.</returns>
  public static List<FixtureEntry> Read(IReadOnlyList<string> committedDirs, string writableDir) {
    List<(string Path, bool IsRecorded)> candidates = [];

    if (!committedDirs.Contains(writableDir)) {
      candidates.AddRange(FindSaves(writableDir).Select(path => (path, true)));
    }

    foreach (string dir in committedDirs.Distinct()) {
      candidates.AddRange(FindSaves(dir).Select(path => (path, false)));
    }

    List<FixtureEntry> entries = [];
    foreach (IGrouping<string, (string Path, bool IsRecorded)> copies in candidates.GroupBy(
        c => Path.GetFileNameWithoutExtension(c.Path), StringComparer.OrdinalIgnoreCase)) {
      (string livePath, bool liveIsRecorded) = copies.First();
      List<(string Path, bool IsRecorded)> hidden = [.. copies.Skip(1)];

      entries.Add(Describe(livePath, liveIsRecorded, [.. hidden.Select(h => h.Path)], hiddenBy: null));
      foreach ((string path, bool isRecorded) in hidden) {
        entries.Add(Describe(path, isRecorded, [], livePath));
      }
    }

    return [.. entries.OrderBy(e => e.FullPath, StringComparer.Ordinal)];
  }

  private static FixtureEntry Describe(string path, bool isRecorded, List<string> hiddenPaths, string? hiddenBy) {
    FileInfo info = new FileInfo(path);
    return new FixtureEntry(
        Path.GetFileNameWithoutExtension(path),
        path,
        isRecorded,
        hiddenPaths,
        hiddenBy,
        info.Exists ? info.Length : 0L,
        info.Exists ? info.LastWriteTime : DateTime.MinValue);
  }

  private static List<string> FindSaves(string directory) {
    if (!Directory.Exists(directory)) {
      return [];
    }

    return [.. Directory.GetFiles(directory, "*" + SaveFilePath.Extension, SearchOption.TopDirectoryOnly).OrderBy(f => f)];
  }
}
