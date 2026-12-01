using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RimWorks.Pickle.Core.Discovery;

/// <summary>What <see cref="SuiteProbe"/> found under the Pickle folders of one mod's load folders.</summary>
public class DiscoveredSuite {
  private readonly IReadOnlyDictionary<string, string> featureLabels;

  /// <summary>Initializes a new instance.</summary>
  /// <param name="modName">The mod the suite belongs to.</param>
  /// <param name="fixturesDir">Committed fixtures, inside the mod.</param>
  /// <param name="writableFixturesDir">Where a newly recorded fixture is written.</param>
  /// <param name="featureFiles">Every <c>.feature</c> file found under the mod's Features folder.</param>
  /// <param name="fixtureFiles">Every fixture that is not shadowed by a recorded copy.</param>
  /// <param name="shadowedFixtures">Recorded fixtures that hide a committed one of the same name, one line each.</param>
  /// <param name="stepsDlls">Step assemblies found under the mod's Assemblies folder.</param>
  /// <param name="fixtureDirs">Each load folder's fixture directory, highest priority first. Defaults to <paramref name="fixturesDir"/> alone.</param>
  /// <param name="featureLabels">A display name per feature path. A path left out shows its file name.</param>
  public DiscoveredSuite(
      string modName,
      string fixturesDir,
      string writableFixturesDir,
      IReadOnlyList<string> featureFiles,
      IReadOnlyList<string> fixtureFiles,
      IReadOnlyList<string> shadowedFixtures,
      IReadOnlyList<string> stepsDlls,
      IReadOnlyList<string>? fixtureDirs = null,
      IReadOnlyDictionary<string, string>? featureLabels = null) {
    ModName = modName;
    FixturesDir = fixturesDir;
    WritableFixturesDir = writableFixturesDir;
    FeatureFiles = featureFiles;
    FixtureFiles = fixtureFiles;
    ShadowedFixtures = shadowedFixtures;
    StepsDlls = stepsDlls;
    FixtureDirs = fixtureDirs ?? [fixturesDir];
    this.featureLabels = featureLabels ?? new Dictionary<string, string>();
  }

  /// <summary>The mod this suite was discovered in.</summary>
  public string ModName { get; }

  /// <summary>Committed fixtures, inside the mod.</summary>
  public string FixturesDir { get; }

  /// <summary>Where a newly recorded fixture is written; equal to FixturesDir on a writable install.</summary>
  public string WritableFixturesDir { get; }

  /// <summary>
  /// Where a newly recorded fixture is written so that it loads. When the writable directory is the mod's own,
  /// it is the highest-priority load folder's directory.
  /// </summary>
  public string RecordDir => WritableFixturesDir == FixturesDir || FixtureDirs.Contains(WritableFixturesDir)
      ? FixtureDirs[0]
      : WritableFixturesDir;

  /// <summary>Every <c>.feature</c> file found under the mod's Features folder.</summary>
  public IReadOnlyList<string> FeatureFiles { get; }

  /// <summary>Every fixture that is not shadowed by a recorded copy.</summary>
  public IReadOnlyList<string> FixtureFiles { get; }

  /// <summary>Recorded fixtures that hide a committed one of the same name, one line each.</summary>
  public IReadOnlyList<string> ShadowedFixtures { get; }

  /// <summary>Step assemblies found under the mod's Assemblies folder.</summary>
  public IReadOnlyList<string> StepsDlls { get; }

  /// <summary>Each load folder's fixture directory, highest priority first.</summary>
  public IReadOnlyList<string> FixtureDirs { get; }

  /// <summary>The name a log line or the runner shows for one of <see cref="FeatureFiles"/>.</summary>
  /// <param name="featurePath">A path from <see cref="FeatureFiles"/>.</param>
  /// <returns>The file name, prefixed with its load folder when that folder is not the mod root.</returns>
  public string FeatureLabel(string featurePath) {
    return featureLabels.TryGetValue(featurePath, out string? label) ? label : Path.GetFileName(featurePath);
  }
}
