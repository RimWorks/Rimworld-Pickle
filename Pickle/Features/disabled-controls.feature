Feature: disabled controls
  A control Pickle turns off takes no click, on every game version.

  Scenario: the Save fixture button is off with no game loaded, so a click opens nothing
    Given the main menu is open
    When the fixtures window opens
    Then window "FixtureManagerDialog" is open
    When I click button keyed "Pickle_SaveFixture"
    Then window "SaveFixtureDialog" is closed
    And no errors were logged
