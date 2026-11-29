using UnityEditor;
using UnityEngine;
using Kiva.Core;

namespace Kiva.EditorTools
{
    // Pick the scene as an asset; store its GUID and current path.
    [CustomPropertyDrawer(typeof(SceneReference))]
    public sealed class SceneReferenceDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var guid = property.FindPropertyRelative("guid");
            var path = property.FindPropertyRelative("path");
            var current = AssetDatabase.LoadAssetAtPath<SceneAsset>(AssetDatabase.GUIDToAssetPath(guid.stringValue));
            using (new EditorGUI.PropertyScope(position, label, property))
            {
                EditorGUI.BeginChangeCheck();
                var picked = (SceneAsset)EditorGUI.ObjectField(position, label, current, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    var pickedPath = picked ? AssetDatabase.GetAssetPath(picked) : "";
                    guid.stringValue = picked ? AssetDatabase.AssetPathToGUID(pickedPath) : "";
                    path.stringValue = pickedPath;
                }
                else if (current)
                {
                    // The scene moved since this was saved. Follow it.
                    var actual = AssetDatabase.GetAssetPath(current);
                    if (path.stringValue != actual) path.stringValue = actual;
                }
            }
        }
    }
}
