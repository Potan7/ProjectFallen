using Runtime.Game.Card.Packs;
using System;
using UnityEditor;

namespace ProjectFallen.Editor.Card.Import
{
    public static class CardJsonImportBatch
    {
        public static void Run()
        {
            CardJsonImportReport report = CardJsonImporter.ImportAll();
            if (!report.Succeeded)
                throw new InvalidOperationException(report.ToString());

            UnityEngine.Debug.Log(report.ToString());
            AssetDatabase.SaveAssets();
        }
    }
}
