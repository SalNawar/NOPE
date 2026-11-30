using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One action the player can issue to the traveller ("Request Passport").</summary>
public struct InteractionAction
{
    /// <summary>Button label.</summary>
    public string label;

    /// <summary>Shown in the panel's centre slot when it has one (the wheel's "&lt; Back"); otherwise listed like any action.</summary>
    public bool centre;

    /// <summary>Optional: drawn in a square at the button's left, the label starting past it (the traveller wheel's kind icons); null keeps a plain label.</summary>
    public Sprite icon;

    /// <summary>A label too long for one line at its full size wraps at that size onto more lines, its ring pill growing in height only (the tell menu's "{category}: {value}"); false keeps the template's one line that shrinks to fit.</summary>
    public bool wrap;

    /// <summary>Invoked when the player issues the action.</summary>
    public Action execute;
}

/// <summary>
/// A list of the interview's current choices: the traveller wheel's ring
/// (laid out by RadialLayoutGroup), or a plain vertical list (the hybrid
/// scene's intercom). Actions are the current interview node's choices
/// (requests, questions, dialog replies), supplied per step by the
/// investigation controller; the panel only renders buttons.
/// </summary>
public sealed class InteractionPanelController : MonoBehaviour
{
    /// <summary>Container the action buttons are spawned under.</summary>
    [SerializeField] private Transform actionsRoot;

    /// <summary>Disabled template button cloned per action.</summary>
    [SerializeField] private Button actionButtonTemplate;

    /// <summary>Optional: where centre actions go (the traveller wheel); none keeps every action in the list.</summary>
    [SerializeField] private Transform centreSlot;

    /// <summary>Optional: the disabled template a centre action is cloned from (the wheel's round BACK button, its arrow in its art: no icon is added); none uses <see cref="actionButtonTemplate"/>.</summary>
    [SerializeField] private Button centreTemplate;

    /// <summary>An action icon's side (reference px; a layout value, like RadialLayoutGroup's sizes).</summary>
    [SerializeField] private float iconSize = 28f;

    /// <summary>The gap between the button's left edge, an action icon and the label (reference px).</summary>
    [SerializeField] private float iconPadding = 8f;

    private readonly List<GameObject> _spawned = new();

    private void Awake()
    {
        if (actionButtonTemplate != null)
            actionButtonTemplate.gameObject.SetActive(false);
        if (centreTemplate != null)
            centreTemplate.gameObject.SetActive(false);
    }

    /// <summary>Replaces the visible actions with the given list.</summary>
    public void SetActions(IReadOnlyList<InteractionAction> actions)
    {
        Clear();

        if (actions == null || actionsRoot == null || actionButtonTemplate == null)
            return;

        foreach (InteractionAction action in actions)
        {
            bool inCentre = action.centre && centreSlot != null;
            bool round = inCentre && centreTemplate != null;
            Button btn = Instantiate(round ? centreTemplate : actionButtonTemplate, inCentre ? centreSlot : actionsRoot);
            btn.gameObject.SetActive(true);
            if (round)
                UiJuice.On(btn); // the round BACK is not skinned by the kit (the pills are), so it gets the press motion and the press cue here
            _spawned.Add(btn.gameObject);

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = action.label;

            if (action.icon != null && !round)
                AddIcon(btn.transform, label, action.icon);

            if (action.wrap && !round)
                Wrap(btn, label);

            Action execute = action.execute;
            btn.onClick.AddListener(() => execute?.Invoke());
        }
    }

    /// <summary>
    /// Puts <paramref name="icon"/> in a square at the button's left edge,
    /// vertically centred, and moves the label's left edge past it. Created on
    /// each spawned button at runtime (the template has no icon), so no builder,
    /// prefab or scene change is needed; the button and its icon are destroyed
    /// together.
    /// </summary>
    private void AddIcon(Transform button, TMP_Text label, Sprite icon)
    {
        var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(button, false);
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(iconPadding, 0f);
        rt.sizeDelta = new Vector2(iconSize, iconSize);

        Image image = go.GetComponent<Image>();
        image.sprite = icon;
        image.preserveAspect = true;
        image.raycastTarget = false;

        if (label != null)
        {
            RectTransform lr = label.rectTransform;
            lr.offsetMin = new Vector2(Mathf.Max(lr.offsetMin.x, iconPadding * 2f + iconSize), lr.offsetMin.y);
        }
    }

    /// <summary>
    /// Lets a label that does not fit one line at its full size wrap at that
    /// size, its pill growing in height only (a LayoutElement min height that
    /// RadialLayoutGroup keeps); a label that fits keeps the template's set-up.
    /// The ring's item size gives the label's room, so only a ring pill wraps.
    /// The template is NoWrap with auto-size down to the kit's floor
    /// (SceneUiKit.SkinText): on its 44 px plate a long value fell to that
    /// floor and still spilled past both ends.
    /// </summary>
    private void Wrap(Button button, TMP_Text label)
    {
        if (label == null || !actionsRoot.TryGetComponent(out RadialLayoutGroup ring))
            return;
        RectTransform lr = label.rectTransform;
        float width = ring.ItemSize.x + lr.offsetMax.x - lr.offsetMin.x;
        if (label.GetPreferredValues(label.text, float.PositiveInfinity, float.PositiveInfinity).x <= width)
            return;
        label.fontSize = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.Normal;
        float room = ring.ItemSize.y + lr.offsetMax.y - lr.offsetMin.y;
        float need = label.GetPreferredValues(label.text, width, float.PositiveInfinity).y;
        if (need > room)
            button.gameObject.AddComponent<LayoutElement>().minHeight = ring.ItemSize.y + need - room;
    }

    /// <summary>
    /// Removes all spawned action buttons. Each is deactivated first: Destroy
    /// waits for the end of the frame, and a layout group must never count a
    /// dying button with the new ones.
    /// </summary>
    public void Clear()
    {
        foreach (GameObject go in _spawned)
        {
            if (go == null)
                continue;

            go.SetActive(false);
            Destroy(go);
        }
        _spawned.Clear();
    }
}
