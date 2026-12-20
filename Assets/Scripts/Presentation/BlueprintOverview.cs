using System.Collections.Generic;
using IdleClickerPeriodicTable.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>Representa las casillas alejadas en un gráfico del viewport preparado en la escena.</summary>
    public sealed class BlueprintOverview : MaskableGraphic
    {
        /// <summary>Color de las fuentes de material en la vista compacta.</summary>
        static readonly Color32 SourceColor = new(115, 191, 219, 255);
        /// <summary>Color de los destinos que reciben material.</summary>
        static readonly Color32 DestinationColor = new(196, 186, 214, 255);
        /// <summary>Color de los puertos de entrada.</summary>
        static readonly Color32 InputColor = new(59, 173, 235, 255);
        /// <summary>Color de la salida del producto principal.</summary>
        static readonly Color32 OutputColor = new(148, 219, 250, 255);
        /// <summary>Color de la salida de residuos.</summary>
        static readonly Color32 WasteColor = new(232, 143, 59, 255);

        /// <summary>Módulos visibles que se dibujan juntos en una sola malla.</summary>
        IReadOnlyList<BlueprintModule> modules;
        /// <summary>El desplazamiento mantiene los módulos alineados con la cuadrícula.</summary>
        Vector2 pan;
        /// <summary>La escala del plano se aplica a los módulos y a sus puertos.</summary>
        float zoom;

        /// <summary>Usa la lista visible que la vista reutiliza al desplazar o ampliar el plano.</summary>
        public void Show(IReadOnlyList<BlueprintModule> visible, Vector2 offset, float scale)
        {
            modules = visible;
            pan = offset;
            zoom = scale;
            SetVerticesDirty();
        }

        /// <summary>Actualiza los colores cuando avanza la simulación.</summary>
        public void RefreshStatus()
        {
            if (modules != null && modules.Count > 0)
                SetVerticesDirty();
        }

        /// <summary>Dibuja la representación compacta de los módulos visibles.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();

            if (modules == null)
                return;

            float bodySize = BlueprintLines.Cell * zoom;
            float portSize = BlueprintLines.PortSize * zoom;
            // uGUI limita los vértices por gráfico, los cuerpos tienen prioridad sobre los puertos si hay muchos módulos.
            int portBudget = (64_000 - modules.Count * 4) / 4;

            foreach (BlueprintModule module in modules)
            {
                Vector2 center = pan + BlueprintLines.Position(module) * zoom;
                BlueprintModel model = module.Model;

                Color32 fill = model.Kind switch
                {
                    BlueprintModelKind.Source => SourceColor,
                    BlueprintModelKind.Destination => DestinationColor,
                    _ => BlueprintModuleView.ActivityColor(module.Activity)
                };

                Square(mesh, center, bodySize, fill);
            }

            foreach (BlueprintModule module in modules)
            {
                BlueprintModel model = module.Model;
                int portCount = model.Inputs.Count + (model.Output != null ? 1 : 0) + (model.Waste != null ? 1 : 0);

                if (portBudget < portCount)
                    break;

                portBudget -= portCount;
                Vector2 center = pan + BlueprintLines.Position(module) * zoom;

                for (int input = 0; input < model.Inputs.Count; input++)
                    Square(mesh, center + BlueprintLines.InputOffset(input, model.Inputs.Count) * zoom, portSize, InputColor);

                if (model.Output != null)
                    Square(mesh, center + BlueprintLines.OutputOffset(false) * zoom, portSize, OutputColor);

                if (model.Waste != null)
                    Square(mesh, center + BlueprintLines.OutputOffset(true) * zoom, portSize, WasteColor);
            }
        }

        /// <summary>Se añade a la malla un cuadrado del tamaño y color indicados, centrado en la posición recibida.</summary>
        static void Square(VertexHelper mesh, Vector2 center, float size, Color32 fill)
        {
            float half = size / 2;
            int start = mesh.currentVertCount;
            mesh.AddVert(center + new Vector2(-half, -half), fill, Vector2.zero);
            mesh.AddVert(center + new Vector2(-half, half), fill, Vector2.zero);
            mesh.AddVert(center + new Vector2(half, half), fill, Vector2.zero);
            mesh.AddVert(center + new Vector2(half, -half), fill, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
