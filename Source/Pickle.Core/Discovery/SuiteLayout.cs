using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RimWorks.Pickle.Core.Discovery;

/// <summary>The folders one mod's Pickle install reads from and writes into.</summary>
public class SuiteLayout {
  /// <summary>The folder a mod puts its features and fixtures in, directly under each load folder.</summary>
  public const string DirectoryName = "Pickle";

  private SuiteLayout(
      string modRoot,
      IReadOnlyList<string> loadFolders,
      string pickleDir,
      string featuresDir,
      string fixturesDir,
      string writableFixturesDir,
      string assembliesDir) {
    ModRoot = modRoot;
    LoadFolders = loadFolders;
    PickleDir = pickleDir;
    FeaturesDir = featuresDir;
    FixturesDir = fixturesDir;
    WritableFixturesDir = writableFixturesDir;
    AssembliesDir = assembliesDir;
  }

  /// <summary>The mod's own folder, which each of its load folders sits under.</summary>
  public string ModRoot { get; }

  /// <summary>
  /// The folders the game loaded for the mod, highest priority first, then the mod root when the game left it out.
  /// Each one may hold a Pickle folder.
  /// </summary>
  public IReadOnlyList<string> LoadFolders { get; }

  /// <summary>The Pickle folder under the mod root.</summary>
  public string PickleDir { get; }

  /// <summary>The Features folder under the mod root.</summary>
  public string FeaturesDir { get; }

  /// <summary>Committed fixtures under the mod root. The fixture routes find a suite by this path.</summary>
  public string FixturesDir { get; }

  /// <summary>
  /// Where a newly recorded fixture is written. Falls back to <see cref="FixturesDir"/> when no
  /// writable root is given, which is the plain desktop install.
  /// </summary>
  public string WritableFixturesDir { get; }

  /// <summary>Where a mod ships its step definition assemblies. Read from the mod root alone.</summary>
  public string AssembliesDir { get; }

  /// <summary>Builds the layout for a mod that loads its root folder alone.</summary>
  /// <param name="modRoot">The mod folder holding Pickle/.</param>
  /// <param name="writableFixturesRoot">A directory Pickle may write into, for a mod folder that is read-only.</param>
  /// <returns>The resolved layout for <paramref name="modRoot"/>.</returns>
  public static SuiteLayout FromModRoot(string modRoot, string? writableFixturesRoot = null) {
    return FromLoadFolders(modRoot, [modRoot], writableFixturesRoot);
  }

  /// <summary>Builds the layout for a mod from the folders the game loaded for it.</summary>
  /// <param name="modRoot">The mod's root folder.</param>
  /// <param name="loadFoldersDescending">The game's <c>foldersToLoadDescendingOrder</c> for the mod, highest priority first. The mod root is added last when it is missing.</param>
  /// <param name="writableFixturesRoot">A directory Pickle may write into, for a mod folder that is read-only.</param>
  /// <returns>The resolved layout for <paramref name="modRoot"/>.</returns>
  public static SuiteLayout FromLoadFolders(
      string modRoot, IReadOnlyList<string> loadFoldersDescending, string? writableFixturesRoot = null) {
    string pickleDir = Path.Combine(modRoot, DirectoryName);
    string featuresDir = Path.Combine(pickleDir, "Features");
    string fixturesDir = Path.Combine(pickleDir, "Fixtures");
    string assembliesDir = Path.Combine(pickleDir, "Assemblies");

    string writableFixturesDir = string.IsNullOrEmpty(writableFixturesRoot)
        ? fixturesDir
        : Path.Combine(writableFixturesRoot, Path.GetFileName(modRoot.TrimEnd(Path.DirectorySeparatorChar)));

    return new SuiteLayout(
        modRoot, [.. loadFoldersDescending.Append(modRoot).Distinct()], pickleDir, featuresDir, fixturesDir, writableFixturesDir, assembliesDir);
  }

  /// <summary>The Pickle folder of each of <see cref="LoadFolders"/> that has one, highest priority first.</summary>
  /// <returns>The existing Pickle folders. The first is where a recorded fixture goes on a writable install.</returns>
  public List<string> PickleDirs() {
    return [.. LoadFolders.Select(folder => Path.Combine(folder, DirectoryName)).Where(Directory.Exists)];
  }
}
