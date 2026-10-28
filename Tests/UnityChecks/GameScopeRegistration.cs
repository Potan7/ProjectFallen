// Validate the real scene registration without running entry points or starting a game.
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/GameScene.unity");
try
{
    Runtime.DI.GameLifetimeScope scope = null;
    foreach (var root in scene.GetRootGameObjects())
    {
        if (root.GetComponentInChildren<Runtime.Shared.CardEncyclopediaWindow>(true) != null)
            throw new System.Exception("GameScene still contains an in-game encyclopedia.");
        foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            if (button.name == "CardEncyclopediaButton")
                throw new System.Exception("GameScene still contains the encyclopedia button.");
    }
    foreach (var root in scene.GetRootGameObjects())
    {
        scope = root.GetComponentInChildren<Runtime.DI.GameLifetimeScope>(true);
        if (scope != null) break;
    }
    if (scope == null) throw new System.Exception("GameScene has no GameLifetimeScope.");
    var builder = new VContainer.ContainerBuilder { ApplicationOrigin = scope };
    typeof(Runtime.DI.GameLifetimeScope).GetMethod("Configure", flags).Invoke(scope, new object[] { builder });
    var registry = typeof(VContainer.ContainerBuilder).GetMethod("BuildRegistry", flags).Invoke(builder, null);
    if (registry == null) throw new System.Exception("Game scope registry was not built.");
    return "PASS: actual GameScene DI registry builds without duplicate implementation conflicts or circular dependencies.";
}
finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
