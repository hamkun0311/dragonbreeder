using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace DragonBreeder.Editor
{
    [InitializeOnLoad]
    public sealed class DragonSkillBuildData : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        static DragonSkillBuildData() { EditorApplication.delayCall += Sync; }
        public void OnPreprocessBuild(BuildReport report) => Sync();
        public static void Sync()
        {
            foreach (string name in new[] { "DragonSkill", "GameBalance" }) {
                string source = "Data/" + name + ".csv";
                string target = "Assets/_DragonBreeder/Resources/Data/" + name + ".csv";
                string text = File.ReadAllText(source);
                if (File.Exists(target) && File.ReadAllText(target) == text) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllText(target, text, new System.Text.UTF8Encoding(false));
                AssetDatabase.ImportAsset(target);
            }
        }
    }
}
