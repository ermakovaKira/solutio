using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Solutio.Audio
{
    /// <summary>
    /// Звук нажатия на любую активную UI-кнопку (Button). Создаётся автоматически при старте,
    /// живёт между сценами. Срабатывает на нажатие ЛКМ по интерактивной кнопке, без правок экранов.
    /// </summary>
    public sealed class UiClickSound : MonoBehaviour
    {
        private static UiClickSound _instance;
        private readonly System.Collections.Generic.List<RaycastResult> _hits = new System.Collections.Generic.List<RaycastResult>();
        private PointerEventData _pointer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null)
            {
                return;
            }

            GameObject go = new GameObject("UiClickSound");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UiClickSound>();
        }

        private void Update()
        {
            if (!Input.GetMouseButtonDown(0) || EventSystem.current == null)
            {
                return;
            }

            if (_pointer == null)
            {
                _pointer = new PointerEventData(EventSystem.current);
            }

            _pointer.position = Input.mousePosition;
            _hits.Clear();
            EventSystem.current.RaycastAll(_pointer, _hits);

            foreach (RaycastResult hit in _hits)
            {
                if (hit.gameObject == null)
                {
                    continue;
                }

                Button button = hit.gameObject.GetComponentInParent<Button>();
                if (button != null)
                {
                    if (button.interactable)
                    {
                        SfxPlayer.Play(AudioPaths.SfxUiClick, 0.8f);
                    }

                    return;
                }
            }
        }
    }
}
