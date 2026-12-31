using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace DragonBreeder.Editor
{
    [InitializeOnLoad]
    public sealed class EquipmentGradeBuildData : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        static EquipmentGradeBuildData() { EditorApplication.delayCall += Sync; }
        public void OnPreprocessBuild(BuildReport report) => Sync();
        public static void Sync()
        {
            const string source = "Data/EquipmentGrade.csv";
            const string target = "Assets/_DragonBreeder/Resources/Data/EquipmentGrade.csv";
            string text = File.ReadAllText(source);
            if (File.Exists(target) && File.ReadAllText(target) == text) return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllText(target, text, new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(target);
        }
    }
}
