using System;
using System.Collections.Generic;
using RimWorks.Pickle.Core.Discovery;
using RimWorks.Pickle.Core.Model;
using RimWorks.Pickle.Core.Run;
using Xunit;

namespace RimWorks.Pickle.Tests;

public class ScenarioFilterTests {
  private const string Path = "/mods/MyMod/Pickle/Features/pawn-steps.feature";

  [Fact]
  public void Tag_term_matches_a_tagged_scenario() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12, "@film"), "@film"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "@film"));
  }

  [Fact]
  public void Mod_name_term_matches_every_scenario_in_that_mod() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "MyMod"));
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "mymod"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "OtherMod"));
  }

  [Fact]
  public void File_name_term_matches_the_whole_feature() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "pawn-steps.feature"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "map-steps.feature"));
  }

  [Fact]
  public void Name_term_matches_a_scenario_by_substring() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("a pawn walks home", 12), "::walks"));
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("a pawn walks home", 12), "::WALKS"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("a pawn walks home", 12), "::sprints"));
  }

  [Fact]
  public void Name_term_can_be_scoped_to_one_feature() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "pawn-steps.feature::walks"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "map-steps.feature::walks"));
  }

  [Fact]
  public void Line_term_matches_one_scenario() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "pawn-steps.feature:12"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "pawn-steps.feature:13"));
  }

  [Fact]
  public void A_windows_path_is_not_read_as_a_line_number() {
    const string windows = @"C:\mods\MyMod\Pickle\Features\pawn-steps.feature";
    Assert.True(ScenarioFilter.Matches("MyMod", windows, Scenario("walks", 12), "pawn-steps.feature"));
  }

  [Fact]
  public void Terms_split_on_commas_and_drop_blanks() {
    Assert.Equal(["@film", "MyMod"], ScenarioFilter.SplitTerms(" @film , MyMod , "));
    Assert.Empty(ScenarioFilter.SplitTerms(null));
    Assert.Empty(ScenarioFilter.SplitTerms(string.Empty));
  }

  [Fact]
  public void An_unmatched_filter_throws_and_lists_what_is_available() {
    InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
        () => ScenarioFilter.FilterFeatures(Features(), "rings"));

    Assert.Contains("filter 'rings' matched no scenarios", ex.Message, StringComparison.Ordinal);
    Assert.Contains("2 features in MyMod: pawn-steps.feature, map-steps.feature", ex.Message, StringComparison.Ordinal);
    Assert.Contains("terms are @tag", ex.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void An_unmatched_filter_lists_a_load_folder_feature_with_its_folder() {
    string modRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
    try {
      string loadFolder = System.IO.Path.Combine(modRoot, "NoOdyssey");
      string rootFeature = System.IO.Path.Combine(modRoot, SuiteLayout.DirectoryName, "Features", "boot.feature");
      string folderFeature = System.IO.Path.Combine(loadFolder, SuiteLayout.DirectoryName, "Features", "boot.feature");
      System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(rootFeature)!);
      System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(folderFeature)!);
      System.IO.File.WriteAllText(rootFeature, string.Empty);
      System.IO.File.WriteAllText(folderFeature, string.Empty);

      DiscoveredSuite suite = SuiteProbe.Probe("MyMod", SuiteLayout.FromLoadFolders(modRoot, [loadFolder, modRoot]))!;
      List<(DiscoveredSuite Suite, FeaturePlan Plan)> features = [
        (suite, new FeaturePlan("boot", new TagSet([]), [Scenario("boots", 3)], folderFeature)),
        (suite, new FeaturePlan("boot", new TagSet([]), [Scenario("boots", 3)], rootFeature)),
      ];

      InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
          () => ScenarioFilter.FilterFeatures(features, "rings"));

      Assert.Contains("2 features in MyMod: NoOdyssey/boot.feature, boot.feature", ex.Message, StringComparison.Ordinal);
    } finally {
      System.IO.Directory.Delete(modRoot, true);
    }
  }

  [Fact]
  public void A_folder_and_file_term_matches_the_feature_in_that_load_folder() {
    const string inFolder = "/mods/MyMod/NoOdyssey/Pickle/Features/boot.feature";
    const string inRoot = "/mods/MyMod/Pickle/Features/boot.feature";

    Assert.True(ScenarioFilter.Matches("MyMod", inFolder, Scenario("boots", 3), "NoOdyssey/boot.feature"));
    Assert.True(ScenarioFilter.Matches("MyMod", inFolder, Scenario("boots", 3), "NoOdyssey/boot.feature:3"));
    Assert.False(ScenarioFilter.Matches("MyMod", inRoot, Scenario("boots", 3), "NoOdyssey/boot.feature"));
  }

  [Fact]
  public void An_empty_filter_keeps_every_feature() {
    Assert.Equal(2, ScenarioFilter.FilterFeatures(Features(), null).Count);
    Assert.Equal(2, ScenarioFilter.FilterFeatures(Features(), string.Empty).Count);
  }

  [Fact]
  public void An_empty_filter_still_throws_when_nothing_was_discovered() {
    InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
        () => ScenarioFilter.FilterFeatures([], null));

    Assert.Contains("no scenarios were discovered", ex.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void An_empty_filter_throws_when_every_feature_is_scenarioless() {
    DiscoveredSuite suite = new DiscoveredSuite("MyMod", "fx", "fx", [], [], [], []);
    List<(DiscoveredSuite Suite, FeaturePlan Plan)> empty =
        [(suite, new FeaturePlan("pawn", new TagSet([]), [], Path))];

    Assert.Throws<InvalidOperationException>(() => ScenarioFilter.FilterFeatures(empty, null));
  }

  [Fact]
  public void A_matching_filter_keeps_only_the_scenarios_it_picks() {
    List<(DiscoveredSuite Suite, FeaturePlan Plan)> kept =
        ScenarioFilter.FilterFeatures(Features(), "pawn-steps.feature::walks");

    (DiscoveredSuite _, FeaturePlan plan) = Assert.Single(kept);
    Assert.Equal("walks", Assert.Single(plan.Scenarios).Name);
  }

  [Fact]
  public void A_file_name_term_matches_without_its_extension() {
    Assert.True(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "pawn-steps"));
    Assert.False(ScenarioFilter.Matches("MyMod", Path, Scenario("walks", 12), "map-steps"));
  }

  [Fact]
  public void An_excluded_term_drops_scenarios_the_includes_picked() {
    List<(DiscoveredSuite Suite, FeaturePlan Plan)> kept =
        ScenarioFilter.FilterFeatures(Features(), "pawn-steps.feature,!@known-defect");

    (DiscoveredSuite _, FeaturePlan plan) = Assert.Single(kept);
    Assert.Equal("walks", Assert.Single(plan.Scenarios).Name);
  }

  [Fact]
  public void An_exclude_only_filter_keeps_every_other_scenario() {
    List<(DiscoveredSuite Suite, FeaturePlan Plan)> kept = ScenarioFilter.FilterFeatures(Features(), "!@known-defect");

    Assert.Equal(2, kept.Count);
    Assert.Equal("walks", Assert.Single(kept[0].Plan.Scenarios).Name);
    Assert.Equal("grows", Assert.Single(kept[1].Plan.Scenarios).Name);
  }

  [Fact]
  public void An_exclusion_beats_an_inclusion_of_the_same_scenario() {
    InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
        () => ScenarioFilter.FilterFeatures(Features(), "@known-defect,!@known-defect"));

    Assert.Contains("matched no scenarios", ex.Message, StringComparison.Ordinal);
    Assert.Contains("a ! prefix excludes", ex.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void An_exclusion_that_empties_the_run_throws() {
    Assert.Throws<InvalidOperationException>(() => ScenarioFilter.FilterFeatures(Features(), "!MyMod"));
  }

  private static List<(DiscoveredSuite Suite, FeaturePlan Plan)> Features() {
    DiscoveredSuite suite = new DiscoveredSuite("MyMod", "fx", "fx", [], [], [], []);
    return [
      (suite, new FeaturePlan("pawn", new TagSet([]), [Scenario("walks", 12), Scenario("sleeps", 20, "@known-defect")], Path)),
      (suite, new FeaturePlan("map", new TagSet([]), [Scenario("grows", 8)], "/mods/MyMod/Pickle/Features/map-steps.feature")),
    ];
  }

  private static ScenarioPlan Scenario(string name, int line, params string[] tags) {
    return new ScenarioPlan(name, new TagSet(tags), new List<StepPlan>(), line);
  }
}
