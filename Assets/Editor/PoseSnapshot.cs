using UnityEditor;
using UnityEngine;

public class PoseSnapshot : EditorWindow
{
    private AnimationClip targetClip;
    private GameObject rigRoot;

    [MenuItem("Tools/Save Pose to Animation Clip")]
    public static void ShowWindow() => GetWindow<PoseSnapshot>("Save Pose");

    private void OnGUI()
    {
        rigRoot = (GameObject)EditorGUILayout.ObjectField("Rig Root Object", rigRoot, typeof(GameObject), true);
        targetClip = (AnimationClip)EditorGUILayout.ObjectField("Target Anim Clip", targetClip, typeof(AnimationClip), false);

        if (GUILayout.Button("Save Current Pose to Frame 0") && rigRoot != null && targetClip != null)
        {
            Undo.RecordObject(targetClip, "Save Pose to Clip");
            foreach (Transform child in rigRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child == rigRoot.transform) continue;
                string path = AnimationUtility.CalculateTransformPath(child, rigRoot.transform);

                SaveCurve(path, "m_LocalPosition.x", child.localPosition.x);
                SaveCurve(path, "m_LocalPosition.y", child.localPosition.y);
                SaveCurve(path, "m_LocalPosition.z", child.localPosition.z);

                Vector3 euler = child.localEulerAngles;
                SaveCurve(path, "localEulerAnglesRaw.x", euler.x);
                SaveCurve(path, "localEulerAnglesRaw.y", euler.y);
                SaveCurve(path, "localEulerAnglesRaw.z", euler.z);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Pose saved to " + targetClip.name);
        }
    }

    private void SaveCurve(string path, string property, float value)
    {
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), property);
        AnimationCurve curve = new AnimationCurve(new Keyframe(0f, value));
        AnimationUtility.SetEditorCurve(targetClip, binding, curve);
    }
}