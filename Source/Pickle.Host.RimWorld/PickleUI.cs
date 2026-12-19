using System.Collections.Generic;
using RimWorks.Pickle.Input;
using UnityEngine;
using Verse;

namespace RimWorks.Pickle;

/// <summary>What a mod's own <c>OnGUI</c> and steps share with Pickle: tagging a rect so a scenario
/// can click it, and reading the labels a window drew.</summary>
public static class PickleUI {
  /// <summary>Records where a rect drew this frame under a tag, for <see cref="PickleContext.Click"/>
  /// and <see cref="PickleContext.Hover"/> to resolve. A no-op outside an active Pickle session.</summary>
  /// <param name="id">The tag a scenario refers to this rect by.</param>
  /// <param name="rect">The rect as drawn, in the caller's local GUI space.</param>
  public static void Tag(string id, Rect rect) {
    TagStore.Record(id, rect);
  }

  /// <summary>Every <c>Widgets.Label</c> text a window drew in the last frame, in draw order. Empty
  /// outside an active Pickle session.</summary>
  /// <param name="window">The open window whose labels to read.</param>
  /// <returns>The label texts, one per draw, so a label drawn twice appears twice.</returns>
  public static IReadOnlyList<string> LabelsDrawnBy(Window window) {
    return LabelStore.DrawnBy(window);
  }
}
