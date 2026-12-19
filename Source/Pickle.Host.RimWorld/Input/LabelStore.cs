using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RimWorks.Pickle.Input;

internal static class LabelStore {
  private static readonly List<(string Text, Window? Window)> Drawn = [];

  public static void Record(string text) {
    if (!TagStore.SessionActive || string.IsNullOrEmpty(text)) {
      return;
    }

    if (Event.current == null || Event.current.type != EventType.Repaint) {
      return;
    }

    Drawn.Add((text, Find.WindowStack?.currentlyDrawnWindow));
  }

  public static void BeginFrame() {
    Drawn.Clear();
  }

  public static List<string> DrawnBy(Window window) {
    List<string> texts = [];
    foreach ((string text, Window? owner) in Drawn) {
      if (owner == window) {
        texts.Add(text);
      }
    }

    return texts;
  }
}
