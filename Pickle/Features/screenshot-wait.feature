Feature: screenshot wait

  Scenario: a screenshot step ends after the host reports the file written
    Given the host reports a screenshot as written 10 frames late
    When I take a screenshot "late-report"
    Then the host has reported the screenshot as written
