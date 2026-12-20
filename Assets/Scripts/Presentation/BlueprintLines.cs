using IdleClickerPeriodicTable.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>La cuadrícula y las conexiones se dibujan en el gráfico que ya trae el área visible del plano.</summary>
    public sealed class BlueprintLines : MaskableGraphic
    {
        /// <summary>Tamaño de cada celda en unidades de referencia del Canvas.</summary>
        public const int Cell = 112;
        /// <summary>Lado de los puertos serializados en el prefab ModuloBlueprint.</summary>
        public const int PortSize = 28;
        /// <summary>Distancia desde el centro del módulo hasta el lado donde se sitúan los puertos.</summary>
        const int PortEdge = 40;
        /// <summary>Se dejan dos unidades de margen entre los puertos de entrada.</summary>
        const int InputSpacing = PortSize + 2;
        /// <summary>Color de las líneas de la cuadrícula.</summary>
        static readonly Color32 GridColor = new(58, 80, 105, 255);
        /// <summary>Color de las conexiones que llevan el producto principal.</summary>
        static readonly Color32 LineColor = new(137, 212, 255, 255);
        /// <summary>El naranja distingue las conexiones de residuos.</summary>
        static readonly Color32 WasteColor = new(255, 174, 85, 255);

        /// <summary>El plano activo aporta los módulos y las conexiones que hay que dibujar.</summary>
        BlueprintPlan plan;
        /// <summary>Desplazamiento de la cuadrícula respecto al centro de la vista.</summary>
        Vector2 pan;
        /// <summary>La escala del plano determina la separación visible entre celdas.</summary>
        float zoom = 1;
        /// <summary>Módulo de origen de la línea que sigue al puntero.</summary>
        BlueprintModule pending;
        /// <summary>Indica si la línea provisional sale del puerto de residuos.</summary>
        bool pendingWaste;
        /// <summary>Extremo libre de la línea provisional en coordenadas de la vista.</summary>
        Vector2 pointer;
        /// <summary>Centro de la celda de destino mientras se arrastra un módulo.</summary>
        Vector2? preview;
        /// <summary>El contorno de la celda cambia de color según se pueda colocar el módulo o no.</summary>
        bool previewValid;

        /// <summary>Actualiza la geometría cuando se desplaza el plano o se cambia una conexión.</summary>
        public void Show(BlueprintPlan design, Vector2 offset, float scale, BlueprintModule from, bool waste, Vector2 cursor,
            Vector2? previewCell, bool canPlace)
        {
            plan = design;
            pan = offset;
            zoom = scale;
            pending = from;
            pendingWaste = waste;
            pointer = cursor;
            preview = previewCell;
            previewValid = canPlace;
            SetVerticesDirty();
        }

        /// <summary>Centro de un módulo respecto del viewport.</summary>
        public static Vector2 Position(BlueprintModule module) => new(module.X * Cell, module.Y * Cell);

        /// <summary>Las dos salidas se colocan en el borde derecho y superior.</summary>
        public static Vector2 OutputOffset(bool waste) => waste ? new(0, PortEdge) : new(PortEdge, 0);

        /// <summary>Las entradas se reparten verticalmente por el borde izquierdo.</summary>
        public static Vector2 InputOffset(int port, int count)
        {
            float spacing = count == 4 ? PortSize : InputSpacing;
            return new(-PortEdge, (count - 1 - port * 2) * (spacing / 2));
        }

        /// <summary>Pinta los trazos visibles, que recorta el RectMask2D ya presente en la escena.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();

            if (plan == null)
                return;

            Rect rect = rectTransform.rect;
            float cellSize = Cell * zoom;
            float halfBoard = (BlueprintPlan.CellRadius + 0.5f) * cellSize;
            float startX = Mathf.Max(rect.xMin, pan.x - halfBoard);
            float endX = Mathf.Min(rect.xMax, pan.x + halfBoard);
            float startY = Mathf.Max(rect.yMin, pan.y - halfBoard);
            float endY = Mathf.Min(rect.yMax, pan.y + halfBoard);

            for (float x = FirstBoundary(startX, pan.x, cellSize); x <= endX; x += cellSize)
                Draw(mesh, new(x, startY), new(x, endY), 1, GridColor);

            for (float y = FirstBoundary(startY, pan.y, cellSize); y <= endY; y += cellSize)
                Draw(mesh, new(startX, y), new(endX, y), 1, GridColor);

            foreach (BlueprintLink link in plan.Links)
            {
                Vector2 from = pan + (Position(link.From) + OutputOffset(link.Waste)) * zoom;
                Vector2 to = pan + (Position(link.To) + InputOffset(link.Input, link.To.Model.Inputs.Count)) * zoom;

                if (Mathf.Max(from.x, to.x) < rect.xMin || Mathf.Min(from.x, to.x) > rect.xMax || Mathf.Max(from.y, to.y) < rect.yMin || Mathf.Min(from.y, to.y) > rect.yMax)
                    continue;

                if (mesh.currentVertCount >= 65_000)
                    break;

                Draw(mesh, from, to, Mathf.Max(1, 3 * zoom), link.Waste ? WasteColor : LineColor);
            }

            if (pending != null)
                Draw(mesh, pan + (Position(pending) + OutputOffset(pendingWaste)) * zoom, pointer, Mathf.Max(1, 2 * zoom),
                    pendingWaste ? WasteColor : LineColor);

            if (preview is Vector2 cell)
            {
                Vector2 half = Vector2.one * (cellSize / 2f);
                Vector2 min = cell - half;
                Vector2 max = cell + half;
                Color32 color = previewValid ? new(116, 218, 147, 255) : new(241, 130, 126, 255);
                float width = Mathf.Max(1, 4 * zoom);
                Draw(mesh, min, new(min.x, max.y), width, color);
                Draw(mesh, new(min.x, max.y), max, width, color);
                Draw(mesh, max, new(max.x, min.y), width, color);
                Draw(mesh, new(max.x, min.y), min, width, color);
            }
        }

        /// <summary>Se busca el primer borde visible de la cuadrícula, a media celda de los centros.</summary>
        static float FirstBoundary(float low, float offset, float cellSize) => offset + (Mathf.Ceil((low - offset) / cellSize - 0.5f) + 0.5f) * cellSize;

        /// <summary>Se añade a la malla un segmento con el grosor y el color indicados.</summary>
        static void Draw(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color32 color)
        {
            Vector2 difference = to - from;

            if (difference.sqrMagnitude < 0.01f)
                return;

            // Una perpendicular al trazo permite dibujar su grosor con cuatro vértices y dos triángulos.
            Vector2 edge = new Vector2(-difference.y, difference.x).normalized * (width / 2);
            int index = mesh.currentVertCount;
            mesh.AddVert(from - edge, color, Vector2.zero);
            mesh.AddVert(from + edge, color, Vector2.zero);
            mesh.AddVert(to + edge, color, Vector2.zero);
            mesh.AddVert(to - edge, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
