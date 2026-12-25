using UnityEditor;
using UnityEditor.SceneManagement;
[InitializeOnLoad]
public static class OpenGame
{
    static OpenGame() { EditorApplication.delayCall += OpenOnce; }
    private static void OpenOnce() {
        if (SessionState.GetBool("DeepSeaRamen.Opened", false)) return;
        SessionState.SetBool("DeepSeaRamen.Opened", true);
        if (!EditorApplication.isPlayingOrWillChangePlaymode && string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path) && !EditorSceneManager.GetActiveScene().isDirty)
            EditorSceneManager.OpenScene("Assets/Scenes/DeepSeaRamen.unity");
    }
}
