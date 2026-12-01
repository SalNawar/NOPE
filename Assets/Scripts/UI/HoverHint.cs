using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// A small tooltip under an overlay control, shown while the pointer is over
/// it (the desk view's "▲ Back": "Esc / right-click", the other ways back).
/// The hint takes no raycasts; it hides when the control hides. A steady hint
/// is a plate on its object instead: always shown, it only grows a little
/// while the pointer is over the object (the PC bezel's "Back to desk" plate:
/// the way back never hides as the pointer goes to it; Saleh, 2026-11-30:
/// "back to desk button disapears and appears as you go to it in the pc").
/// </summary>
public sealed class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    /// <summary>How fast a steady hint grows and shrinks (a multiple of its rest size per second).</summary>
    private const float ScaleSpeed = 1.2f;

    /// <summary>The hint shown while hovered (a child of this control, inactive otherwise; a steady hint's is built active).</summary>
    [SerializeField] private GameObject hint;

    /// <summary>On: the hint is always shown and grows to <see cref="hoverScale"/> while the pointer is over the control. Off: it shows only while hovered.</summary>
    [SerializeField] private bool steady;

    /// <summary>A steady hint's size while hovered, as a multiple of its rest size.</summary>
    [SerializeField, Min(1f)] private float hoverScale = 1.1f;

    private bool _hovered;

    private void Awake() => Refresh();

    private void OnDisable()
    {
        _hovered = false;
        if (steady && hint != null)
            hint.transform.localScale = Vector3.one; // a hidden control gets no pointer exit
        Refresh();
    }

    /// <summary>The pointer is over the control: the hint shows (a steady one grows).</summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
        Refresh();
    }

    /// <summary>The pointer left the control: the hint hides (a steady one shrinks back).</summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
        Refresh();
    }

    /// <summary>A steady hint eases toward its hovered or rest size.</summary>
    private void Update()
    {
        if (!steady || hint == null)
            return;
        float size = hint.transform.localScale.x;
        float next = HintPlate.Size(size, _hovered, hoverScale, ScaleSpeed, Time.unscaledDeltaTime);
        if (!Mathf.Approximately(size, next))
            hint.transform.localScale = Vector3.one * next;
    }

    /// <summary>Shows or hides the hint as <see cref="HintPlate.Shown"/> says (a plain hint hides with its control, a steady plate stays).</summary>
    private void Refresh()
    {
        bool on = HintPlate.Shown(steady, _hovered);
        if (hint != null && hint.activeSelf != on)
            hint.SetActive(on);
    }
}
