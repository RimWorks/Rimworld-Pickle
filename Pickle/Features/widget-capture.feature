Feature: widget capture
  A click step presses a draggable button such as a labeled checkbox, and a step reads back
  the labels each window drew.

  Scenario: a click ticks a labeled checkbox, and a second click clears it
    Given the main menu is open
    When the widget test window opens
    Then the widget test checkbox is clear
    When I click "pickle-smoke:checkbox"
    Then the widget test checkbox is ticked
    When I click "pickle-smoke:checkbox"
    Then the widget test checkbox is clear
    And no errors were logged

  Scenario: each window's labels are read back under that window, a checkbox label among them
    Given the main menu is open
    When the widget test window opens
    And a window Pickle owns opens
    Then window "WidgetTestWindow" shows a label containing "Pickle label probe"
    And window "WidgetTestWindow" shows a label containing "Pickle checkbox probe"
    And window "TagClickTestWindow" shows a label containing "Click Me"
    And window "WidgetTestWindow" shows no label containing "Click Me"
    And window "TagClickTestWindow" shows no label containing "Pickle"
    And no errors were logged
