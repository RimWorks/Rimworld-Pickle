using System.IO;
using RimWorks.Pickle.Core.Discovery;
using Xunit;

namespace RimWorks.Pickle.Tests;

public class SuiteLayoutTests {
  [Fact]
  public void FromModRoot_ComposesPathsCorrectly() {
    string modRoot = "/home/user/rimworld/mods/TestMod";

    SuiteLayout layout = SuiteLayout.FromModRoot(modRoot);

    Assert.Equal(Path.Combine(modRoot, SuiteLayout.DirectoryName, "Features"), layout.FeaturesDir);
    Assert.Equal(Path.Combine(modRoot, SuiteLayout.DirectoryName, "Fixtures"), layout.FixturesDir);
    Assert.Equal(Path.Combine(modRoot, SuiteLayout.DirectoryName, "Assemblies"), layout.AssembliesDir);
  }

  [Fact]
  public void RecordDir_WhenWritableIsALoadFolder_IsTheHighestPriorityFolder() {
    string[] dirs = ["/m/NoOdyssey/Pickle/Fixtures", "/m/Pickle/Fixtures"];
    DiscoveredSuite suite = new("M", "/m/Pickle/Fixtures", "/m/Pickle/Fixtures", [], [], [], []) { FixtureDirs = dirs };

    Assert.Equal("/m/NoOdyssey/Pickle/Fixtures", suite.RecordDir);
  }

  [Fact]
  public void RecordDir_WhenWritableIsSeparate_IsTheWritableDir() {
    string[] dirs = ["/m/Pickle/Fixtures"];
    DiscoveredSuite suite = new("M", "/m/Pickle/Fixtures", "/data/M", [], [], [], []) { FixtureDirs = dirs };

    Assert.Equal("/data/M", suite.RecordDir);
  }

  [Fact]
  public void FromModRoot_UsesPathCombine() {
    string modRoot = "TestMod";

    SuiteLayout layout = SuiteLayout.FromModRoot(modRoot);

    string expectedFeatures = Path.Combine(modRoot, SuiteLayout.DirectoryName, "Features");
    Assert.Equal(expectedFeatures, layout.FeaturesDir);
  }

  [Fact]
  public void FromModRoot_WithNoWritableRoot_WritesWhereItReads() {
    SuiteLayout layout = SuiteLayout.FromModRoot("/mods/TestMod");

    Assert.Equal(layout.FixturesDir, layout.WritableFixturesDir);
  }

  [Fact]
  public void FromModRoot_WithWritableRoot_NamesTheFolderAfterTheMod() {
    SuiteLayout layout = SuiteLayout.FromModRoot("/mods/TestMod", "/data/PickleFixtures");

    Assert.Equal(Path.Combine("/mods/TestMod", SuiteLayout.DirectoryName, "Fixtures"), layout.FixturesDir);
    Assert.Equal(Path.Combine("/data/PickleFixtures", "TestMod"), layout.WritableFixturesDir);
  }

  [Fact]
  public void FromModRoot_LoadsTheRootFolderAlone() {
    SuiteLayout layout = SuiteLayout.FromModRoot("/mods/TestMod");

    Assert.Equal(["/mods/TestMod"], layout.LoadFolders);
  }

  [Fact]
  public void FromLoadFolders_KeepsTheGameOrderAndReadsAssembliesFromTheRoot() {
    SuiteLayout layout = SuiteLayout.FromLoadFolders(
        "/mods/TestMod", ["/mods/TestMod/NoOdyssey", "/mods/TestMod/1.7", "/mods/TestMod"], "/data/PickleFixtures");

    Assert.Equal(["/mods/TestMod/NoOdyssey", "/mods/TestMod/1.7", "/mods/TestMod"], layout.LoadFolders);
    Assert.Equal(Path.Combine("/mods/TestMod", SuiteLayout.DirectoryName, "Fixtures"), layout.FixturesDir);
    Assert.Equal(Path.Combine("/mods/TestMod", SuiteLayout.DirectoryName, "Assemblies"), layout.AssembliesDir);
    Assert.Equal(Path.Combine("/data/PickleFixtures", "TestMod"), layout.WritableFixturesDir);
  }

  [Fact]
  public void FromLoadFolders_ListsAFolderTheGameNamesTwiceOnce() {
    SuiteLayout layout = SuiteLayout.FromLoadFolders("/mods/TestMod", ["/mods/TestMod/1.7", "/mods/TestMod", "/mods/TestMod/1.7"]);

    Assert.Equal(["/mods/TestMod/1.7", "/mods/TestMod"], layout.LoadFolders);
  }

  [Fact]
  public void FromLoadFolders_WhenTheGameLeavesTheRootOut_ReadsItLast() {
    SuiteLayout layout = SuiteLayout.FromLoadFolders("/mods/TestMod", ["/mods/TestMod/1.6", "/mods/TestMod/Common"]);

    Assert.Equal(["/mods/TestMod/1.6", "/mods/TestMod/Common", "/mods/TestMod"], layout.LoadFolders);
  }

  [Fact]
  public void FromLoadFolders_KeepsTheRootWhereTheGameListsIt() {
    SuiteLayout layout = SuiteLayout.FromLoadFolders("/mods/TestMod", ["/mods/TestMod/1.6", "/mods/TestMod", "/mods/TestMod/Common"]);

    Assert.Equal(["/mods/TestMod/1.6", "/mods/TestMod", "/mods/TestMod/Common"], layout.LoadFolders);
  }

  [Fact]
  public void RecordDir_OnAWritableInstallWithNoRootPickleFolder_IsTheLoadFolderFixtures() {
    string[] dirs = ["/m/NoOdyssey/Pickle/Fixtures"];
    DiscoveredSuite suite = new("M", "/m/Pickle/Fixtures", "/m/Pickle/Fixtures", [], [], [], []) { FixtureDirs = dirs };

    Assert.Equal("/m/NoOdyssey/Pickle/Fixtures", suite.RecordDir);
  }

  [Fact]
  public void FromModRoot_WithTrailingSeparator_StillNamesTheMod() {
    SuiteLayout layout = SuiteLayout.FromModRoot("/mods/TestMod" + Path.DirectorySeparatorChar, "/data/PickleFixtures");

    Assert.Equal(Path.Combine("/data/PickleFixtures", "TestMod"), layout.WritableFixturesDir);
  }
}
