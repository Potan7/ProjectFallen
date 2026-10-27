using System;
using System.IO;
using Runtime.Game.Card.Packs;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectFallen.Editor.Card.Import
{
    internal sealed class CardPackBuildProcessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 &&
                report.summary.platform != BuildTarget.StandaloneLinux64 &&
                report.summary.platform != BuildTarget.StandaloneOSX)
                throw new BuildFailedException("JSON card packs currently support desktop builds.");
            Export();
        }

        public static void Export()
        {
            string source = Path.GetFullPath(CardJsonImporter.SourceFolder);
            using var catalog = CardPackLoader.Load(new[] { source });
            string destination = Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, "CardPacks"));
            string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "StreamingAssets/CardPacks"));
            if (!string.Equals(destination, expected, StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Unexpected card-pack export path.");
            string marker = Path.Combine(destination, ".generated-by-projectfallen");
            if (Directory.Exists(destination) && (File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
                throw new BuildFailedException("CardPacks export destination cannot be a link.");
            if (Directory.Exists(destination) && !File.Exists(marker))
                throw new BuildFailedException("CardPacks export folder already contains unowned files: " + destination);
            if (Directory.Exists(destination)) Directory.Delete(destination, true);
            Directory.CreateDirectory(destination);
            File.WriteAllText(marker, "Generated from Assets/GameData/CardPacks; do not edit.");
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file);
                if (extension != ".json" && !extension.Equals(".png", StringComparison.OrdinalIgnoreCase)) continue;
                string output = Path.Combine(destination, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.Copy(file, output, true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
