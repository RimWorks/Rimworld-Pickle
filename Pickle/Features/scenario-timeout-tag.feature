Feature: a scenario's timeout tag
  The watchdog stops a run when one scenario takes longer than the run's scenario timeout,
  120 seconds by default. A scenario tagged @timeout gets that many seconds instead.

  @timeout:180
  Scenario: a scenario tagged with a longer timeout outlasts the run default
    When I wait 150 seconds of real time
