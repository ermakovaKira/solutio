using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 16. Отрисовка окружностей и отрезков через LineRenderer (зоны агро, метки сторон под героями).
    /// Точки окружности пишутся в общий буфер — без аллокаций при повторной перестройке.
    /// </summary>
    public static class CircleLine
    {
        public const int DefaultSegments = 64;

        private static readonly Vector3[] Buffer = new Vector3[256];

        /// <summary>Создаёт дочерний объект с LineRenderer в локальных координатах родителя.</summary>
        public static LineRenderer Create(Transform parent, string name, Material material, float width, int sortingOrder)
        {
            GameObject lineObject = new GameObject(name);
            lineObject.transform.SetParent(parent, false);

            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = sortingOrder;
            return line;
        }

        /// <summary>Перестраивает LineRenderer в эллипс (radiusY = radiusX * squash) с центром в нуле.</summary>
        public static void SetEllipse(LineRenderer line, float radius, float squash, int segments = DefaultSegments)
        {
            int count = Mathf.Clamp(segments, 8, Buffer.Length);
            float step = Mathf.PI * 2f / count;

            for (int i = 0; i < count; i++)
            {
                float angle = step * i;
                Buffer[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * squash, 0f);
            }

            line.loop = true;
            line.positionCount = count;
            line.SetPositions(Buffer);
        }

        /// <summary>Задаёт цвет линии целиком.</summary>
        public static void SetColor(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
        }
    }
}
