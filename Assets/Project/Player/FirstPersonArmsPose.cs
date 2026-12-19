using System.Collections.Generic;
using UnityEngine;

/// Поза рук от первого лица для WRAD ARMS. Вешается на объект FirstPersonArms.
public class FirstPersonArmsPose : MonoBehaviour
{
    private static readonly Dictionary<string, Quaternion> Rotations = new()
    {
        { "shoulder.r", new Quaternion(-0.493046f, 0.506929f, -0.503509f, 0.496395f) },
        { "bicep.r", new Quaternion(0.376083f, 0.130516f, -0.525935f, 0.751611f) },
        { "forearm.r", new Quaternion(0.395963f, -0.082222f, -0.022889f, 0.914292f) },
        { "wrist.r", new Quaternion(-0.274167f, -0.049252f, -0.049144f, 0.959162f) },
        { "finger_pinky1.r", new Quaternion(-0.200405f, 0.159842f, -0.706463f, 0.659696f) },
        { "finger_pinky2.r", new Quaternion(-0.146274f, 0.309558f, -0.610957f, 0.713799f) },
        { "finger_pinky3.r", new Quaternion(-0.125613f, 0.217902f, -0.363466f, 0.897013f) },
        { "finger_ring1.r", new Quaternion(-0.173520f, 0.080425f, -0.718575f, 0.668635f) },
        { "finger_ring2.r", new Quaternion(-0.178432f, 0.233394f, -0.588473f, 0.753252f) },
        { "finger_ring3.r", new Quaternion(-0.087854f, 0.169758f, -0.353561f, 0.915674f) },
        { "finger_middle1.r", new Quaternion(-0.005719f, 0.193796f, -0.676656f, 0.710315f) },
        { "finger_middle2.r", new Quaternion(0.095684f, 0.180819f, -0.694038f, 0.690261f) },
        { "finger_middle3.r", new Quaternion(0.033234f, 0.090154f, -0.299464f, 0.949257f) },
        { "finger_index1.r", new Quaternion(0.092682f, 0.138851f, -0.609082f, 0.775338f) },
        { "finger_index2.r", new Quaternion(0.150464f, 0.044964f, -0.685406f, 0.711026f) },
        { "finger_index3.r", new Quaternion(0.076372f, 0.027508f, -0.294860f, 0.952086f) },
        { "finger_thumb1.r", new Quaternion(0.057095f, -0.174752f, -0.220170f, 0.957981f) },
        { "finger_thumb2.r", new Quaternion(-0.369943f, 0.088750f, 0.113473f, 0.917818f) },
        { "finger_thumb3.r", new Quaternion(-0.365903f, -0.011326f, 0.148653f, 0.918634f) },
        { "forearm.Twist0.r", new Quaternion(0.000000f, 0.005796f, 0.000000f, 0.999983f) },
        { "forearm.Twist1.r", new Quaternion(0.000000f, -0.011082f, 0.000000f, 0.999939f) },
        { "shoulder.l", new Quaternion(0.503508f, 0.496395f, 0.493046f, 0.506929f) },
        { "bicep.l", new Quaternion(-0.148895f, -0.489686f, 0.430824f, 0.743255f) },
        { "forearm.l", new Quaternion(0.828968f, 0.085324f, 0.103244f, 0.543021f) },
        { "wrist.l", new Quaternion(-0.414273f, 0.125423f, 0.015977f, 0.901328f) },
        { "finger_pinky1.l", new Quaternion(-0.207260f, -0.056430f, 0.415526f, 0.883854f) },
        { "finger_pinky2.l", new Quaternion(-0.078122f, -0.137856f, 0.293414f, 0.942763f) },
        { "finger_pinky3.l", new Quaternion(-0.068096f, -0.071833f, 0.119218f, 0.987922f) },
        { "finger_ring1.l", new Quaternion(-0.151400f, 0.009432f, 0.415819f, 0.896707f) },
        { "finger_ring2.l", new Quaternion(-0.095440f, -0.102198f, 0.222981f, 0.964741f) },
        { "finger_ring3.l", new Quaternion(-0.032075f, -0.057038f, 0.087823f, 0.993984f) },
        { "finger_middle1.l", new Quaternion(-0.040631f, -0.156762f, 0.352632f, 0.921643f) },
        { "finger_middle2.l", new Quaternion(0.031566f, -0.074072f, 0.313312f, 0.946231f) },
        { "finger_middle3.l", new Quaternion(-0.011956f, 0.003575f, -0.009686f, 0.999875f) },
        { "finger_index1.l", new Quaternion(0.072467f, -0.140711f, 0.303720f, 0.939523f) },
        { "finger_index2.l", new Quaternion(0.046726f, -0.033668f, 0.290983f, 0.954993f) },
        { "finger_index3.l", new Quaternion(-0.003912f, -0.006150f, 0.006116f, 0.999955f) },
        { "finger_thumb1.l", new Quaternion(0.207967f, 0.196919f, 0.291451f, 0.912704f) },
        { "finger_thumb2.l", new Quaternion(-0.233596f, -0.072635f, -0.019288f, 0.969425f) },
        { "finger_thumb3.l", new Quaternion(-0.186064f, 0.024709f, -0.043930f, 0.981244f) },
        { "forearm.Twist0.l", new Quaternion(0.000000f, -0.005796f, 0.000000f, 0.999983f) },
        { "forearm.Twist1.l", new Quaternion(0.000000f, 0.099141f, 0.000000f, 0.995073f) },
    };

    private static readonly Dictionary<string, Vector3> Positions = new()
    {
        { "shoulder.r", new Vector3(-0.015000f, 0.044870f, -0.010761f) },
        { "shoulder.l", new Vector3(-0.020000f, 0.052870f, 0.004761f) },
    };

    /// Точка в правой кисти для инструмента: ось Y идёт вдоль рукояти.
    public Transform ToolAnchor { get; private set; }

    private void Awake() => Apply();

    [ContextMenu("Apply Pose")]
    public void Apply()
    {
        var bones = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t != transform) bones.TryAdd(t.name, t);

        if (!bones.TryGetValue("root", out Transform skeletonRoot) ||
            !bones.ContainsKey("wrist.r"))
        {
            Debug.LogError("FirstPersonArmsPose: кости WRAD ARMS не найдены.", this);
            return;
        }

        // Значения ниже рассчитаны именно для таких родительских Transform.
        transform.localPosition = new Vector3(0f, -0.35f, 0.45f);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        Transform armature = skeletonRoot.parent;   // внутренний arms
        armature.localPosition = Vector3.zero;
        armature.localRotation = Quaternion.identity;
        armature.localScale = Vector3.one;

        Transform model = armature.parent;          // родительский FBX arms
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.Euler(0f, 180f, 0f);
        model.localScale = Vector3.one * 10f;

        foreach (var pair in Rotations)
            if (bones.TryGetValue(pair.Key, out Transform bone))
                bone.localRotation = pair.Value;

        foreach (var pair in Positions)
            if (bones.TryGetValue(pair.Key, out Transform bone))
                bone.localPosition = pair.Value;

        Transform wrist = bones["wrist.r"];
        ToolAnchor = wrist.Find("ToolAnchor");
        if (ToolAnchor == null)
        {
            ToolAnchor = new GameObject("ToolAnchor").transform;
            ToolAnchor.SetParent(wrist, false);
        }
        ToolAnchor.localPosition = new Vector3(0.002245f, 0.004986f, -0.001792f);
        ToolAnchor.localRotation = new Quaternion(0.058390f, 0.779614f, 0.621261f, 0.053170f);
        ToolAnchor.localScale = Vector3.one * 0.1f; // компенсирует масштаб 10 у модели
    }
}
