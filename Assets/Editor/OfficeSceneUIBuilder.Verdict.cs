using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// The office builder's verdict feedback: the verdict ribbon (the citation
/// slip is a desk paper now: DeskController.PrintSlip).
/// Part of <see cref="OfficeSceneUIBuilder"/>; carved out of OfficeSceneUIBuilder.Kit.cs by P0-A (pure move). Owner: FEEDBACK.
/// </summary>
public static partial class OfficeSceneUIBuilder
{
    /// <summary>
    /// The verdict ribbon (sheet 05), rebuilt each run: top centre, the case
    /// HUD's compare strip's place (they never show together), inactive; its
    /// face is the kit's ribbon (OfficeUIController picks green, red or
    /// brass per verdict) and its line in bone capitals. Returns the strip.
    /// </summary>
    private static Transform BuildVerdictRibbon(Transform overlay, out Image ribbon, out TMP_Text line)
    {
        DestroyChildIfPresent(overlay, "VerdictStrip");
        Transform strip = Panel(overlay, "VerdictStrip", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TopStripTop - VerdictStripSize.y / 2f),
                                VerdictStripSize, ScreenStripColor, ThemeRoleId.ScreenStrip);
        ((RectTransform)strip).pivot = Center;
        strip.GetComponent<Image>().raycastTarget = false;
        ribbon = KitSkin(strip, UiKitNames.VerdictRibbon(null, false), _kit != null ? _kit.overlayScale : 2f);
        line = Text(strip, "VerdictText", "", 30, TextAlignmentOptions.Center, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.86f), Color.white, ThemeRoleId.ScreenStrip, fit: true);
        line.raycastTarget = false;
        if (_kit != null)
            SceneUiKit.SkinText(line, _kit, KitText.Ribbon, VerdictStripSize.y, _kit.InkOn(UiKitNames.VerdictRibbon(null, false)));
        strip.gameObject.SetActive(false);
        return strip;
    }
}
