using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// Makes an office object clickable: a collider on it or on a child (on the
/// Interactable layer, found by the office camera's PhysicsRaycaster) raises
/// <see cref="onClick"/> on a pointer click while <see cref="Interactable"/>
/// is true. The hover outline draws <see cref="Outline"/>'s meshes (the
/// paper's sheet; for an art prop the office binder hands over the prop's own
/// renderers), or nothing but the hand cursor when the list is empty (a hit
/// zone). Only a left-click acts (Papers, Please's controls, Saleh
/// 2026-10-06: a right-click backs out, ControlRules), and never the release
/// of a drag (BUG-23: "a drag never fires a click"; a decoration dragged by
/// its prop's click box plays no click). Designers wire the response in the
/// inspector.
/// </summary>
public sealed class Clickable : MonoBehaviour, IPointerClickHandler, IPointerDownHandler
{
    /// <summary>Raised on a click while interactable.</summary>
    public UnityEvent onClick = new UnityEvent();

    /// <summary>When false, clicks are ignored.</summary>
    [SerializeField] private bool interactable = true;

    /// <summary>The renderers the hover outline draws (empty: the hand cursor only).</summary>
    [SerializeField] private Renderer[] outline = System.Array.Empty<Renderer>();

    /// <summary>Gets or sets whether clicks are accepted.</summary>
    public bool Interactable { get => interactable; set => interactable = value; }

    /// <summary>The renderers the hover outline draws.</summary>
    public IReadOnlyList<Renderer> Outline => outline ?? System.Array.Empty<Renderer>();

    /// <summary>Sets what the hover outline draws (the office binder: an art prop's renderers).</summary>
    public void SetOutline(Renderer[] renderers) => outline = renderers ?? System.Array.Empty<Renderer>();

    /// <summary>Raised on a left press while not interactable, before any drag (a desk machine in the office view: DeskTools takes the player to the desk view); null for every other box.</summary>
    public System.Action DeadClick { get; set; }

    /// <summary>Handles a pointer click from the EventSystem: a left-click only, never the end of a drag.</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (interactable && eventData.button == PointerEventData.InputButton.Left && !eventData.dragging)
            onClick.Invoke();
    }

    /// <summary>Raised on a left press while interactable, before the click (which comes on the release): the press cue of an in-world control (the AVAILABLE sign); null for every other box.</summary>
    public System.Action Pressed { get; set; }

    /// <summary>A left press on a box that is not interactable raises <see cref="DeadClick"/> at once (a press that turns into a drag asks too); on one that is, <see cref="Pressed"/>.</summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;
        if (interactable)
            Pressed?.Invoke();
        else
            DeadClick?.Invoke();
    }
}
