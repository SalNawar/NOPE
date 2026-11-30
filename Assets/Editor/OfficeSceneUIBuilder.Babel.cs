using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The office builder's BABEL rack.
/// Part of <see cref="OfficeSceneUIBuilder"/>; carved out of OfficeSceneUIBuilder.Upgrades.cs by P0-A (pure move). Owner: none in Phase A (reserved for BABEL-TUNER).
/// </summary>
public static partial class OfficeSceneUIBuilder
{
    private static BabelRack BuildBabelRack(Transform root)
    {
        Transform host = PropHost(root, "BabelRack", BabelRackModel, PropArt.BabelRack, out Transform m);
        if (host == null)
            return null;
        BabelRack rack = GetOrAdd<BabelRack>(host.gameObject);
        Transform b = m.Find("BabelRack");
        var levers = new Object[BabelTuner.Switches];
        var leverClicks = new Object[BabelTuner.Switches];
        Bounds face = LocalBounds(b, host);
        for (int i = 0; i < BabelTuner.Switches; i++)
        {
            // a plain lever under the bays on the front face (-Z): the model has none (Saleh's tuner, desk-interaction-63)
            Transform lever = EnsureChild(b, "TunerLever_" + i);
            lever.localPosition = b.InverseTransformPoint(host.TransformPoint(new Vector3(face.center.x + (i - 1.5f) * face.size.x * 0.16f, face.min.y + face.size.y * 0.12f, face.min.z)));
            lever.localScale = Vector3.one;
            DestroyChildIfPresent(lever, "Stick");
            PrimitivePart(lever, "Stick", PrimitiveType.Cube, new Vector3(0f, 0f, -0.01f), new Vector3(0.012f, 0.012f, 0.03f), PropMaterial("Babel_Brass"));
            levers[i] = lever;
            leverClicks[i] = PropClick(host, "LeverClick_" + i, lever, 0.01f);
        }
        var so = new SerializedObject(rack);
        SetArray(so, "levers", levers);
        SetArray(so, "leverClicks", leverClicks);
        SetArray(so, "cartridges", Enumerable.Range(0, 4).Select(i => (Object)b.Find("Cartridge_" + i)).ToArray());
        SetArray(so, "lamps", Enumerable.Range(0, 4).Select(i => (Object)b.Find($"Cartridge_{i}/CartridgeLED_{i}").GetComponent<Renderer>()).ToArray());
        SetRef(so, "needle", b.Find("Needle"));
        SetRef(so, "click", PropClick(host, "Click", b));
        SetRef(so, "sound", host.GetComponent<AudioSource>());
        so.ApplyModifiedProperties();
        return rack;
    }
}
