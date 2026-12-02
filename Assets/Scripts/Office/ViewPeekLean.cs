using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// The view peek's lean on one office camera (ViewPeek): after the camera's own pipeline (its breathing and impulses
/// stay on top), its place, turn and lens move <see cref="Weight"/> of the way toward <see cref="Toward"/>'s pose. At
/// weight 0 it changes nothing. The brain blends from the leaned state, so a view change from a peek starts where the
/// peek is.
/// </summary>
[AddComponentMenu("")]
public sealed class ViewPeekLean : CinemachineExtension
{
    /// <summary>The camera of the view the lean goes toward.</summary>
    public CinemachineCamera Toward;

    /// <summary>How far toward it (0 none, 1 the whole way).</summary>
    public float Weight;

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || Weight <= 0f || Toward == null)
            return;
        Transform to = Toward.transform;
        state.RawPosition = Vector3.Lerp(state.RawPosition, to.position, Weight);
        state.RawOrientation = Quaternion.Slerp(state.RawOrientation, to.rotation, Weight);
        state.Lens.FieldOfView = Mathf.Lerp(state.Lens.FieldOfView, Toward.Lens.FieldOfView, Weight);
    }
}
