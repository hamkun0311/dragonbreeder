using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DragonBreeder.EditorTools
{
    public sealed class PixelFxExportWindow : EditorWindow
    {
        string effect = "fire/torch";
        string status = "Node >=18 must be on PATH. Category and * patterns are supported.";
        Process process;
        [MenuItem("DragonBreeder/PixelFX/Render and import")]
        static void Open() => GetWindow<PixelFxExportWindow>("PixelFX");
        void OnGUI()
        {
            effect = EditorGUILayout.TextField("Effect ID / category", effect);
            EditorGUILayout.HelpBox(status, MessageType.Info);
            using (new EditorGUI.DisabledScope(process != null))
                if (GUILayout.Button("Render PNG + JSON, then import")) Render();
            if (GUILayout.Button("Open catalog")) Application.OpenURL("https://patch-gg.github.io/pixelfx/");
        }
        void Render()
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(effect, @"^[a-zA-Z0-9_/*-]+$")) { status = "Use a library ID, category or wildcard."; return; }
            try {
                process = Process.Start(new ProcessStartInfo("node", "Tools/PixelFX/export.mjs " + effect) {
                    WorkingDirectory = Directory.GetParent(Application.dataPath).FullName,
                    UseShellExecute = false, CreateNoWindow = true
                });
                status = "Rendering...";
                EditorApplication.update += Poll;
            } catch (Exception e) { status = e.Message; process?.Dispose(); process = null; }
        }
        void Poll()
        {
            if (process == null || !process.HasExited) return;
            EditorApplication.update -= Poll;
            int code = process.ExitCode; process.Dispose(); process = null;
            if (code != 0) { status = "Export failed, exit code " + code + ". Run the export script in a terminal for details."; Repaint(); return; }
            try { AssetDatabase.Refresh(); PixelFxImporter.ImportAll(); status = "Rendered and imported. Prefabs are next to PNG + JSON."; }
            catch (Exception e) { status = e.Message; UnityEngine.Debug.LogException(e); }
            Repaint();
        }
        void OnDisable() { EditorApplication.update -= Poll; process?.Dispose(); process = null; }
    }
}
