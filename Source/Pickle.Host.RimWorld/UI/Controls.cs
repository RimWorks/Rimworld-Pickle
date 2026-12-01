using UnityEngine;
using Verse;

namespace RimWorks.Pickle.UI;

internal static class Controls {
  internal static bool Button(Rect rect, string label) {
    return Widgets.ButtonText(rect, label) && GUI.enabled;
  }

  internal static bool Invisible(Rect rect) {
    return Widgets.ButtonInvisible(rect) && GUI.enabled;
  }

  internal static void Checkbox(Rect rect, string label, ref bool value) {
    bool before = value;
    Widgets.CheckboxLabeled(rect, label, ref value);
    if (!GUI.enabled) {
      value = before;
    }
  }
}
