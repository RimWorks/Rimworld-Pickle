Feature: record a save from a scenario
  A scenario records the running game as a save of a mod's suite, and a later scenario loads it by name.

  Scenario: a scenario records the running game as a save
    Given the save "test-colony" is loaded
    And a colonist "Recorder" exists
    And "Recorder" is given hediff "Flu"
    When I record the save "pickle-recorded-colony" for the mod "Pickle"
    Then no errors were logged

  Scenario: the recorded save loads by its name
    Given the save "pickle-recorded-colony" is loaded
    Then "Recorder" has hediff "Flu"
    And no errors were logged
