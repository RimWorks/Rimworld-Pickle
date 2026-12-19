using System.Xml;
using HarmonyLib;
using RimWorks.Pickle.Patching;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimWorks.Pickle.Patches.Harmony;

/// <summary>
/// Pickle's hooks expressed as Harmony patches. Registered at the lower priority,
/// so Concord wins when both libraries are active.
/// </summary>
[StaticConstructorOnStartup]
public class HarmonyBackend : IPatchBackend {
  private const string BackendName = "Harmony";

  static HarmonyBackend() {
    PatchBackends.Register(new HarmonyBackend(), PatchBackends.HarmonyPriority);
  }

  /// <inheritdoc/>
  public string Name => BackendName;

  /// <summary>Prefix on <see cref="UIRoot.UIRootOnGUI"/> that runs Pickle's per-frame work before the game draws.</summary>
  public static void UIRootOnGUIPrefix() {
    PickleHooks.BeforeUIRootOnGUI();
  }

  /// <summary>Postfix on <see cref="UIRoot.UIRootOnGUI"/> that runs Pickle's per-frame work after the game draws.</summary>
  public static void UIRootOnGUIPostfix() {
    PickleHooks.AfterUIRootOnGUI();
  }

  /// <summary>Postfix on <see cref="MainMenuDrawer.DoMainMenuControls"/> that draws Pickle's runner button.</summary>
  /// <param name="rect">The rect the main menu just laid its controls out in.</param>
  public static void MainMenuControlsPostfix(Rect rect) {
    PickleHooks.AfterMainMenuControls(rect);
  }

  /// <summary>Postfix on <c>Widgets.ButtonText</c> that lets Pickle capture the button for a click step.</summary>
  /// <param name="rect">The rect the button was drawn in.</param>
  /// <param name="label">The button's label text.</param>
  public static void ButtonTextPostfix(Rect rect, string label) {
    PickleHooks.AfterButtonText(rect, label);
  }

  /// <summary>Postfix on <see cref="Widgets.ButtonInvisible"/> that reports a click a step asked for.</summary>
  /// <param name="butRect">The rect the button was drawn in.</param>
  /// <param name="__result">The button's own answer, raised to <c>true</c> for a requested click.</param>
  public static void ButtonInvisiblePostfix(Rect butRect, ref bool __result) {
    if (!__result && PickleHooks.ShouldReportClick(butRect)) {
      __result = true;
    }
  }

  /// <summary>Postfix on <see cref="Widgets.ButtonInvisibleDraggable"/> that reports a click a step asked for as a press.</summary>
  /// <param name="butRect">The rect the button was drawn in.</param>
  /// <param name="__result">The button's own answer, raised from idle to pressed for a requested click.</param>
  public static void ButtonInvisibleDraggablePostfix(Rect butRect, ref Widgets.DraggableResult __result) {
    if (__result == Widgets.DraggableResult.Idle && PickleHooks.ShouldReportClick(butRect)) {
      __result = Widgets.DraggableResult.Pressed;
    }
  }

  /// <summary>Postfix on <c>Widgets.Label</c> that lets Pickle record the text for the window drawing it.</summary>
  /// <param name="label">The label's text.</param>
  public static void LabelPostfix(string label) {
    PickleHooks.AfterLabel(label);
  }

  /// <summary>Postfix on <see cref="Mouse.IsOver"/> that reports the pointer over a hovered rect.</summary>
  /// <param name="rect">The rect being tested.</param>
  /// <param name="__result">Whether the real pointer is over it, raised to <c>true</c> for a hover step.</param>
  public static void IsOverPostfix(Rect rect, ref bool __result) {
    if (!__result && PickleHooks.ShouldReportHover(rect)) {
      __result = true;
    }
  }

  /// <summary>Prefix on <see cref="WindowStack.Add"/> that can drop a window autorun wants suppressed.</summary>
  /// <param name="window">The window about to be added.</param>
  /// <returns><c>false</c> to skip adding the window, <c>true</c> to let it through.</returns>
  // Harmony skips the original when a prefix returns false.
  public static bool AddPrefix(Window window) {
    return PickleHooks.ShouldAddWindow(window);
  }

  /// <summary>Prefix on <see cref="LoadedModManager.ApplyPatches"/> that records which mod owns each patch.</summary>
  /// <param name="xmlDoc">The XML document about to be patched.</param>
  public static void ApplyPatchesPrefix(XmlDocument xmlDoc) {
    PickleHooks.BeforeApplyPatches(xmlDoc);
  }

  /// <summary>Prefix on <see cref="LoadedModManager.ClearCachedPatches"/> that clears Pickle's patch attribution cache alongside it.</summary>
  public static void ClearCachedPatchesPrefix() {
    PickleHooks.BeforeClearCachedPatches();
  }

  /// <summary>Postfix on <see cref="PatchProbe.Target"/> that proves Harmony runs what it accepts.</summary>
  public static void ProbeTargetPostfix() {
    PatchProbe.Record(BackendName);
  }

  /// <inheritdoc/>
  public bool Probe() {
    new HarmonyLib.Harmony("rimworks.pickle.probe").Patch(
        typeof(PatchProbe).GetMethod(nameof(PatchProbe.Target)),
        postfix: Handler(nameof(ProbeTargetPostfix)));

    return PatchProbe.Fired(BackendName);
  }

  /// <inheritdoc/>
  public void ApplyEarly() {
    HarmonyLib.Harmony harmony = new HarmonyLib.Harmony("rimworks.pickle.early");

    harmony.Patch(
        typeof(LoadedModManager).GetMethod(nameof(LoadedModManager.ApplyPatches)),
        prefix: Handler(nameof(ApplyPatchesPrefix)));

    harmony.Patch(
        typeof(LoadedModManager).GetMethod(nameof(LoadedModManager.ClearCachedPatches)),
        prefix: Handler(nameof(ClearCachedPatchesPrefix)));
  }

  /// <inheritdoc/>
  public void Apply() {
    HarmonyLib.Harmony harmony = new HarmonyLib.Harmony("rimworks.pickle");

    harmony.Patch(
        typeof(UIRoot).GetMethod(nameof(UIRoot.UIRootOnGUI)),
        prefix: Handler(nameof(UIRootOnGUIPrefix)),
        postfix: Handler(nameof(UIRootOnGUIPostfix)));

    harmony.Patch(
        typeof(Widgets).GetMethod(
            nameof(Widgets.ButtonText),
            [typeof(Rect), typeof(string), typeof(bool), typeof(bool), typeof(Color), typeof(bool), typeof(TextAnchor?)]),
        postfix: Handler(nameof(ButtonTextPostfix)));

    harmony.Patch(
        typeof(Widgets).GetMethod(nameof(Widgets.ButtonInvisible)),
        postfix: Handler(nameof(ButtonInvisiblePostfix)));

    harmony.Patch(
        typeof(Widgets).GetMethod(nameof(Widgets.ButtonInvisibleDraggable), [typeof(Rect), typeof(bool)]),
        postfix: Handler(nameof(ButtonInvisibleDraggablePostfix)));

    harmony.Patch(
        typeof(Widgets).GetMethod(nameof(Widgets.Label), [typeof(Rect), typeof(string)]),
        postfix: Handler(nameof(LabelPostfix)));

    harmony.Patch(
        typeof(Mouse).GetMethod(nameof(Mouse.IsOver)),
        postfix: Handler(nameof(IsOverPostfix)));

    harmony.Patch(
        typeof(WindowStack).GetMethod(nameof(WindowStack.Add)),
        prefix: Handler(nameof(AddPrefix)));

    harmony.Patch(
        typeof(MainMenuDrawer).GetMethod(nameof(MainMenuDrawer.DoMainMenuControls)),
        postfix: Handler(nameof(MainMenuControlsPostfix)));
  }

  private static HarmonyMethod Handler(string name) {
    return new HarmonyMethod(typeof(HarmonyBackend).GetMethod(name));
  }
}
