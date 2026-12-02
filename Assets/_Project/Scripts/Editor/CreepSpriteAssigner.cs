using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Solutio.Battle;

namespace Solutio.EditorTools
{
    /// <summary>Назначает спрайты крипов (кадры A/B) в слоты CreepSpawner открытой сцены.</summary>
    public static class CreepSpriteAssigner
    {
        private const string Folder = "Assets/_Project/Sprites/Creeps/";
        private static readonly string[] Types = { "Melee", "Ranged", "Siege" };

        [MenuItem("Solutio/Назначить спрайты крипов")]
        public static void Assign()
        {
            CreepSpawner spawner = Object.FindFirstObjectByType<CreepSpawner>();
            if (spawner == null)
            {
                Debug.LogError("[CreepSpriteAssigner] CreepSpawner не найден. Открой сцену BattleMap.");
                return;
            }

            SerializedObject so = new SerializedObject(spawner);
            Fill(so.FindProperty("userSprites"), "Blue", "A");
            Fill(so.FindProperty("userStepSprites"), "Blue", "B");
            Fill(so.FindProperty("aiSprites"), "Red", "A");
            Fill(so.FindProperty("aiStepSprites"), "Red", "B");
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(spawner);
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
            Debug.Log("[CreepSpriteAssigner] Спрайты назначены. Сохрани сцену (Cmd+S).");
        }

        private static void Fill(SerializedProperty array, string side, string frame)
        {
            array.arraySize = Types.Length;
            for (int i = 0; i < Types.Length; i++)
            {
                string path = $"{Folder}Creep_{side}_{Types[i]}_{frame}.png";
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    Debug.LogWarning($"[CreepSpriteAssigner] Не найден спрайт: {path}");
                }

                array.GetArrayElementAtIndex(i).objectReferenceValue = sprite;
            }
        }
    }
}
