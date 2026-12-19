using RimWorks.Pickle.UI;
using UnityEngine;
using Verse;

namespace RimWorks.Pickle.Runtime;

internal class WidgetTestWindow : PickleWindow {
  internal const string CheckboxTag = "pickle-smoke:checkbox";

  public WidgetTestWindow() {
    doCloseX = true;
  }

  public override Vector2 InitialSize => new Vector2(300, 120);

  internal static bool Ticked { get; set; }

  public override void DoWindowContents(Rect inRect) {
    Widgets.Label(new Rect(0, 0, 260, 24), "Pickle label probe");

    Rect checkboxRect = new Rect(0, 30, 260, 24);
    PickleUI.Tag(CheckboxTag, checkboxRect);
    bool ticked = Ticked;
    Widgets.CheckboxLabeled(checkboxRect, "Pickle checkbox probe", ref ticked);
    Ticked = ticked;
  }
}
