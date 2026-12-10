using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Solutio.UI
{
    /// <summary>
    /// День 20. Статический реестр «зон прокрутки»: боевые плашки регистрируют свой RectTransform,
    /// камера спрашивает IsPointerOverScrollable и не зумит карту, пока курсор над плашкой.
    /// Чистая точка связи, камера не знает о конкретных панелях.
    /// </summary>
    public static class UiScrollGuard
    {
        private static readonly List<RectTransform> Zones = new List<RectTransform>(4);

        /// <summary>Регистрирует зону (повторная регистрация игнорируется).</summary>
        public static void Register(RectTransform zone)
        {
            if (zone != null && !Zones.Contains(zone))
            {
                Zones.Add(zone);
            }
        }

        /// <summary>Снимает зону (вызывать из OnDestroy/OnDisable плашки).</summary>
        public static void Unregister(RectTransform zone)
        {
            Zones.Remove(zone);
        }

        /// <summary>true, если курсор стоит над любой зарегистрированной плашкой.</summary>
        public static bool IsPointerOverScrollable(Vector2 screenPoint, Camera uiCamera)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                RectTransform zone = Zones[i];
                if (zone == null)
                {
                    Zones.RemoveAt(i);
                    continue;
                }

                if (zone.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(zone, screenPoint, uiCamera))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
