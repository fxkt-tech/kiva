using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using Kiva.Core;
using Kiva.Workshop;

namespace Kiva.EditorTools
{
    // Fails the build when a level or a gameplay scene points at a scene the player cannot load.
    public sealed class SceneReferenceAudit : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public static string Check(SceneReference reference, bool required)
        {
            if (reference == null || reference.IsEmpty) return required ? "没有选择场景" : null;
            var actual = AssetDatabase.GUIDToAssetPath(reference.Guid);
            if (string.IsNullOrEmpty(actual)) return $"场景已删除：{reference.Path}";
            if (actual != reference.Path) return $"场景已移动到 {actual}，请重新保存引用（记录的是 {reference.Path}）";
            if (reference.BuildIndex < 0) return $"{reference.Path} 不在构建列表里，或在列表里被禁用";
            return null;
        }

        public static List<string> LevelProblems()
        {
            var problems = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(LevelDefinition)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
                var problem = Check(level.Scene, true);
                if (problem != null) problems.Add($"{path}：{problem}");
                if (!level.Stage) problems.Add($"{path}：没有关联关卡数据");
            }
            return problems;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var problems = LevelProblems();
            if (problems.Count > 0) throw new BuildFailedException("关卡入口有误：\n" + string.Join("\n", problems));
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return; // Also called when entering play mode.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var gameplay in root.GetComponentsInChildren<GameplayScene>(true))
                {
                    var problem = Check(gameplay.Lobby, true);
                    if (problem != null)
                        throw new BuildFailedException($"{scene.path} 的返回大厅场景有误：{problem}");
                }
        }
    }
}
