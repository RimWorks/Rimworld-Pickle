using System;
using System.IO;
using System.Linq;
using RimWorks.Pickle.Core.Discovery;
using Xunit;

namespace RimWorks.Pickle.Tests;

public class SuiteProbeTests {
  [Fact]
  public void Probe_WithAllSubdirs_ReturnsSuiteWithAllFiles() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string pickleDir = Path.Combine(tempDir, SuiteLayout.DirectoryName);
      string featuresDir = Path.Combine(pickleDir, "Features");
      string fixturesDir = Path.Combine(pickleDir, "Fixtures");
      string assembliesDir = Path.Combine(pickleDir, "Assemblies");

      Directory.CreateDirectory(featuresDir);
      Directory.CreateDirectory(fixturesDir);
      Directory.CreateDirectory(assembliesDir);

      File.WriteAllText(Path.Combine(featuresDir, "test1.feature"), "Feature: Test 1");
      File.WriteAllText(Path.Combine(featuresDir, "test2.feature"), "Feature: Test 2");
      File.WriteAllText(Path.Combine(fixturesDir, "fixture1.rws"), string.Empty);
      File.WriteAllText(Path.Combine(assembliesDir, "steps.dll"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(tempDir);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal("TestMod", suite.ModName);
      Assert.Equal(2, suite.FeatureFiles.Count);
      Assert.Contains(Path.Combine(featuresDir, "test1.feature"), suite.FeatureFiles);
      Assert.Contains(Path.Combine(featuresDir, "test2.feature"), suite.FeatureFiles);
      Assert.Single(suite.FixtureFiles);
      Assert.Contains(Path.Combine(fixturesDir, "fixture1.rws"), suite.FixtureFiles);
      Assert.Single(suite.StepsDlls);
      Assert.Contains(Path.Combine(assembliesDir, "steps.dll"), suite.StepsDlls);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithMissingSubdirs_ReturnsEmptyLists() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string pickleDir = Path.Combine(tempDir, SuiteLayout.DirectoryName);
      Directory.CreateDirectory(pickleDir);

      SuiteLayout layout = SuiteLayout.FromModRoot(tempDir);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Empty(suite.FeatureFiles);
      Assert.Empty(suite.FixtureFiles);
      Assert.Empty(suite.StepsDlls);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithNoPicleDir_ReturnsNull() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      Directory.CreateDirectory(tempDir);

      SuiteLayout layout = SuiteLayout.FromModRoot(tempDir);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.Null(suite);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithRecursiveFeatures_FindsAllFiles() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string pickleDir = Path.Combine(tempDir, SuiteLayout.DirectoryName);
      string featuresDir = Path.Combine(pickleDir, "Features");
      string subDir = Path.Combine(featuresDir, "subdir");

      Directory.CreateDirectory(subDir);

      File.WriteAllText(Path.Combine(featuresDir, "test1.feature"), string.Empty);
      File.WriteAllText(Path.Combine(subDir, "test2.feature"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(tempDir);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal(2, suite.FeatureFiles.Count);
      Assert.Contains(Path.Combine(featuresDir, "test1.feature"), suite.FeatureFiles);
      Assert.Contains(Path.Combine(subDir, "test2.feature"), suite.FeatureFiles);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_ReturnsSortedResults() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string pickleDir = Path.Combine(tempDir, SuiteLayout.DirectoryName);
      string featuresDir = Path.Combine(pickleDir, "Features");
      string fixturesDir = Path.Combine(pickleDir, "Fixtures");
      string assembliesDir = Path.Combine(pickleDir, "Assemblies");

      Directory.CreateDirectory(featuresDir);
      Directory.CreateDirectory(fixturesDir);
      Directory.CreateDirectory(assembliesDir);

      File.WriteAllText(Path.Combine(featuresDir, "z.feature"), string.Empty);
      File.WriteAllText(Path.Combine(featuresDir, "a.feature"), string.Empty);
      File.WriteAllText(Path.Combine(fixturesDir, "z.rws"), string.Empty);
      File.WriteAllText(Path.Combine(fixturesDir, "a.rws"), string.Empty);
      File.WriteAllText(Path.Combine(assembliesDir, "z.dll"), string.Empty);
      File.WriteAllText(Path.Combine(assembliesDir, "a.dll"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(tempDir);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal([Path.Combine(featuresDir, "a.feature"), Path.Combine(featuresDir, "z.feature")], suite.FeatureFiles);
      Assert.Equal([Path.Combine(fixturesDir, "a.rws"), Path.Combine(fixturesDir, "z.rws")], suite.FixtureFiles);
      Assert.Equal([Path.Combine(assembliesDir, "a.dll"), Path.Combine(assembliesDir, "z.dll")], suite.StepsDlls);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithWritableRoot_FindsFixturesInBothDirs() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string fixturesDir = Path.Combine(tempDir, "TestMod", SuiteLayout.DirectoryName, "Fixtures");
      string writableDir = Path.Combine(tempDir, "writable", "TestMod");
      Directory.CreateDirectory(fixturesDir);
      Directory.CreateDirectory(writableDir);

      File.WriteAllText(Path.Combine(fixturesDir, "committed.rws"), string.Empty);
      File.WriteAllText(Path.Combine(writableDir, "recorded.rws"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(
          Path.Combine(tempDir, "TestMod"), Path.Combine(tempDir, "writable"));
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal(2, suite.FixtureFiles.Count);
      Assert.Contains(Path.Combine(fixturesDir, "committed.rws"), suite.FixtureFiles);
      Assert.Contains(Path.Combine(writableDir, "recorded.rws"), suite.FixtureFiles);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithSameNameInBothDirs_PrefersTheRecordedOne() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string fixturesDir = Path.Combine(tempDir, "TestMod", SuiteLayout.DirectoryName, "Fixtures");
      string writableDir = Path.Combine(tempDir, "writable", "TestMod");
      Directory.CreateDirectory(fixturesDir);
      Directory.CreateDirectory(writableDir);

      File.WriteAllText(Path.Combine(fixturesDir, "one-planet.rws"), string.Empty);
      File.WriteAllText(Path.Combine(writableDir, "one-planet.rws"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(
          Path.Combine(tempDir, "TestMod"), Path.Combine(tempDir, "writable"));
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Single(suite.FixtureFiles);
      Assert.Equal(Path.Combine(writableDir, "one-planet.rws"), suite.FixtureFiles[0]);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WhenARecordedFixtureShadowsACommittedOne_SaysSo() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string fixturesDir = Path.Combine(tempDir, "TestMod", SuiteLayout.DirectoryName, "Fixtures");
      string writableDir = Path.Combine(tempDir, "writable", "TestMod");
      Directory.CreateDirectory(fixturesDir);
      Directory.CreateDirectory(writableDir);

      File.WriteAllText(Path.Combine(fixturesDir, "one-planet.rws"), string.Empty);
      File.WriteAllText(Path.Combine(writableDir, "one-planet.rws"), string.Empty);
      File.WriteAllText(Path.Combine(writableDir, "only-recorded.rws"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(
          Path.Combine(tempDir, "TestMod"), Path.Combine(tempDir, "writable"));
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      string shadow = Assert.Single(suite.ShadowedFixtures);
      Assert.Contains("one-planet", shadow);
      Assert.Contains(writableDir, shadow);
      Assert.Contains(fixturesDir, shadow);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }

  [Fact]
  public void Probe_WithFeaturesInTwoLoadFolders_AddsThemIntoOneSuite() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "NoOdyssey");
      string rootFeatures = Path.Combine(modRoot, SuiteLayout.DirectoryName, "Features");
      string folderFeatures = Path.Combine(loadFolder, SuiteLayout.DirectoryName, "Features");
      Directory.CreateDirectory(rootFeatures);
      Directory.CreateDirectory(folderFeatures);

      File.WriteAllText(Path.Combine(rootFeatures, "surface.feature"), string.Empty);
      File.WriteAllText(Path.Combine(rootFeatures, "boot.feature"), string.Empty);
      File.WriteAllText(Path.Combine(folderFeatures, "boot.feature"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromLoadFolders(modRoot, [loadFolder, modRoot]);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal(3, suite.FeatureFiles.Count);
      Assert.Equal("boot.feature", suite.FeatureLabel(Path.Combine(rootFeatures, "boot.feature")));
      Assert.Equal("surface.feature", suite.FeatureLabel(Path.Combine(rootFeatures, "surface.feature")));
      Assert.Equal("NoOdyssey/boot.feature", suite.FeatureLabel(Path.Combine(folderFeatures, "boot.feature")));
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_SkipsALoadFolderThatIsMissingOrHasNoPickleFolder() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string rootFeatures = Path.Combine(modRoot, SuiteLayout.DirectoryName, "Features");
      string noPickle = Path.Combine(modRoot, "1.7");
      Directory.CreateDirectory(rootFeatures);
      Directory.CreateDirectory(Path.Combine(noPickle, "Defs"));
      File.WriteAllText(Path.Combine(rootFeatures, "surface.feature"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromLoadFolders(modRoot, [Path.Combine(modRoot, "Missing"), noPickle, modRoot]);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal([Path.Combine(rootFeatures, "surface.feature")], suite.FeatureFiles);
      Assert.Equal([Path.Combine(modRoot, SuiteLayout.DirectoryName, "Fixtures")], suite.FixtureDirs);
      Assert.False(Directory.Exists(Path.Combine(modRoot, "Missing")));
      Assert.False(Directory.Exists(Path.Combine(noPickle, SuiteLayout.DirectoryName)));
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WithAPickleFolderOnlyInALoadFolder_FindsTheSuite() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "NoOdyssey");
      string folderFeatures = Path.Combine(loadFolder, SuiteLayout.DirectoryName, "Features");
      Directory.CreateDirectory(folderFeatures);
      File.WriteAllText(Path.Combine(folderFeatures, "airless.feature"), string.Empty);

      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", SuiteLayout.FromLoadFolders(modRoot, [loadFolder]));

      Assert.NotNull(suite);
      Assert.Equal([Path.Combine(folderFeatures, "airless.feature")], suite.FeatureFiles);
      Assert.Equal(Path.Combine(modRoot, SuiteLayout.DirectoryName, "Fixtures"), suite.FixturesDir);
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WhenTheGameLeavesOutARootWithAPickleFolder_StillReadsTheRootLast() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "1.6");
      string rootPickle = Path.Combine(modRoot, SuiteLayout.DirectoryName);
      string folderPickle = Path.Combine(loadFolder, SuiteLayout.DirectoryName);
      Directory.CreateDirectory(Path.Combine(rootPickle, "Features"));
      Directory.CreateDirectory(Path.Combine(rootPickle, "Fixtures"));
      Directory.CreateDirectory(Path.Combine(folderPickle, "Fixtures"));
      File.WriteAllText(Path.Combine(rootPickle, "Features", "surface.feature"), string.Empty);
      File.WriteAllText(Path.Combine(rootPickle, "Fixtures", "colony.rws"), string.Empty);
      File.WriteAllText(Path.Combine(folderPickle, "Fixtures", "colony.rws"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromLoadFolders(modRoot, [loadFolder]);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal([folderPickle, rootPickle], layout.PickleDirs());
      Assert.Equal([Path.Combine(rootPickle, "Features", "surface.feature")], suite.FeatureFiles);
      Assert.Equal("surface.feature", suite.FeatureLabel(suite.FeatureFiles[0]));
      Assert.Equal([Path.Combine(folderPickle, "Fixtures", "colony.rws")], suite.FixtureFiles);
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WhenTheGameLeavesOutARootWithNoPickleFolder_RecordsIntoTheLoadFolder() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "NoOdyssey");
      string folderPickle = Path.Combine(loadFolder, SuiteLayout.DirectoryName);
      Directory.CreateDirectory(Path.Combine(folderPickle, "Features"));
      File.WriteAllText(Path.Combine(folderPickle, "Features", "airless.feature"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromLoadFolders(modRoot, [loadFolder]);
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Equal([folderPickle], layout.PickleDirs());
      Assert.Equal([Path.Combine(folderPickle, "Fixtures")], suite.FixtureDirs);
      Assert.Equal(Path.Combine(folderPickle, "Fixtures"), suite.RecordDir);
      Assert.False(Directory.Exists(Path.Combine(modRoot, SuiteLayout.DirectoryName)));
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WithNoLoadFolderHoldingAPickleFolder_ReturnsNull() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      Directory.CreateDirectory(Path.Combine(modRoot, "1.7"));

      Assert.Null(SuiteProbe.Probe("TestMod", SuiteLayout.FromLoadFolders(modRoot, [Path.Combine(modRoot, "1.7"), modRoot])));
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_ReadsStepAssembliesFromTheModRootAlone() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "NoOdyssey");
      string rootAssemblies = Path.Combine(modRoot, SuiteLayout.DirectoryName, "Assemblies");
      string folderAssemblies = Path.Combine(loadFolder, SuiteLayout.DirectoryName, "Assemblies");
      Directory.CreateDirectory(rootAssemblies);
      Directory.CreateDirectory(folderAssemblies);
      File.WriteAllText(Path.Combine(rootAssemblies, "root.dll"), string.Empty);
      File.WriteAllText(Path.Combine(folderAssemblies, "folder.dll"), string.Empty);

      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", SuiteLayout.FromLoadFolders(modRoot, [loadFolder, modRoot]));

      Assert.NotNull(suite);
      Assert.Equal([Path.Combine(rootAssemblies, "root.dll")], suite.StepsDlls);
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WithOneSaveNameInTwoLoadFolders_LoadsTheFirstFolderInTheGameOrder() {
    string modRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = Path.Combine(modRoot, "NoOdyssey");
      string rootFixtures = Path.Combine(modRoot, SuiteLayout.DirectoryName, "Fixtures");
      string folderFixtures = Path.Combine(loadFolder, SuiteLayout.DirectoryName, "Fixtures");
      Directory.CreateDirectory(rootFixtures);
      Directory.CreateDirectory(folderFixtures);
      File.WriteAllText(Path.Combine(rootFixtures, "multi-planet.rws"), string.Empty);
      File.WriteAllText(Path.Combine(rootFixtures, "gravship-crew.rws"), string.Empty);
      File.WriteAllText(Path.Combine(folderFixtures, "multi-planet.rws"), string.Empty);

      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", SuiteLayout.FromLoadFolders(modRoot, [loadFolder, modRoot]));

      Assert.NotNull(suite);
      Assert.Equal(
          [Path.Combine(folderFixtures, "multi-planet.rws"), Path.Combine(rootFixtures, "gravship-crew.rws")],
          suite.FixtureFiles.OrderBy(f => f, StringComparer.Ordinal));
      Assert.Empty(suite.ShadowedFixtures);
    } finally {
      Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void Probe_WithNoCollision_ReportsNoShadowing() {
    string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string fixturesDir = Path.Combine(tempDir, "TestMod", SuiteLayout.DirectoryName, "Fixtures");
      Directory.CreateDirectory(fixturesDir);
      File.WriteAllText(Path.Combine(fixturesDir, "one-planet.rws"), string.Empty);

      SuiteLayout layout = SuiteLayout.FromModRoot(Path.Combine(tempDir, "TestMod"));
      DiscoveredSuite? suite = SuiteProbe.Probe("TestMod", layout);

      Assert.NotNull(suite);
      Assert.Empty(suite.ShadowedFixtures);
    } finally {
      Directory.Delete(tempDir, true);
    }
  }
}
