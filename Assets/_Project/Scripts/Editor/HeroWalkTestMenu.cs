using Solutio.Heroes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Solutio.EditorTools
{
    /// <summary>Временная сцена: все герои идут прямо по серому фону. Сцена не сохраняется.</summary>
    public static class HeroWalkTestMenu
    {
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Heroes";
        private const int PerRow = 6;
        private const float RowStep = 1.1f;

        [MenuItem("Solutio/Проверка ходьбы героев")]
        private static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            string[] guids = AssetDatabase.FindAssets("t:Prefab Hero_", new[] { PrefabsFolder });
            int count = guids.Length;
            int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)PerRow));
            float top = (rows - 1) * RowStep * 0.5f;

            for (int i = 0; i < count; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    continue;
                }

                int row = i / PerRow;
                int col = i % PerRow;
                float startX = -6f + col * 0.4f;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.position = new Vector3(startX, top - row * RowStep, 0f);
                HeroWalkTester tester = go.AddComponent<HeroWalkTester>();
                tester.Configure(0.6f, -6f, 6f);
            }

            GameObject camObject = new GameObject("TestCamera");
            Camera cam = camObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(2f, rows * RowStep * 0.5f + 0.6f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.45f, 0.45f, 1f);
            camObject.transform.position = new Vector3(0f, 0f, -10f);

            EditorApplication.isPlaying = true;
        }
    }
}
