using IdleClickerPeriodicTable.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>Cada módulo visible usa las variantes y los puertos que ya están preparados en el prefab.</summary>
    public sealed class BlueprintModuleView : MonoBehaviour
    {
        /// <summary>Color del módulo en reposo.</summary>
        static readonly Color32 IdleColor = new(220, 227, 235, 255);
        /// <summary>El verde indica que se ha procesado un lote.</summary>
        static readonly Color32 ActiveColor = new(116, 218, 147, 255);
        /// <summary>El rojo indica que falta material o espacio para producir.</summary>
        static readonly Color32 BlockedColor = new(241, 130, 126, 255);

        /// <summary>Las variantes visuales siguen el orden de BlueprintModelKind.</summary>
        [SerializeField] Image[] bodies;
        /// <summary>Puertos ya diseñados a la izquierda, derecha y arriba.</summary>
        [SerializeField] Image[] inputs;
        /// <summary>Los puertos de producto y residuo se muestran según las salidas del modelo.</summary>
        [SerializeField] Image output, waste;
        /// <summary>Identificación del módulo y texto flotante preparado en el prefab.</summary>
        [SerializeField] Text label, floatingText;
        /// <summary>El grupo controla la opacidad del texto flotante de producción.</summary>
        [SerializeField] CanvasGroup floatingGroup;

        /// <summary>El rectángulo principal sitúa el módulo en el plano y aplica el zoom.</summary>
        RectTransform root;
        /// <summary>Módulo que ocupa este hueco reutilizable de la vista.</summary>
        BlueprintModule shown;
        /// <summary>La imagen del modelo actual cambia de color según su actividad.</summary>
        Image body;
        /// <summary>La animación desplaza y desvanece la cantidad producida.</summary>
        FloatingProduction animation;

        /// <summary>El módulo que ocupa este hueco de la vista, o un valor nulo si está libre.</summary>
        public BlueprintModule Module => shown;

        /// <summary>Asigna una celda visible sin crear ni reordenar la jerarquía.</summary>
        public void Show(BlueprintModule module, Vector2 position, float zoom)
        {
            if (root == null)
            {
                root = (RectTransform)transform;
                animation = new(floatingText.rectTransform, floatingGroup);
            }

            root.anchoredPosition = position;
            root.localScale = new(zoom, zoom, 1);

            if (module != shown)
                Bind(module);

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            RefreshStatus();
        }

        /// <summary>El hueco queda libre hasta que otra unidad entre en el área visible.</summary>
        public void Hide()
        {
            shown = null;

            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>Refresca el estado y muestra la cantidad producida en el segundo actual.</summary>
        public void ShowProduction()
        {
            if (shown == null)
                return;

            RefreshStatus();

            if (shown.Produced <= 0)
                return;

            floatingText.text = GamePreferences.Translate("economy.gain", shown.Produced);
            animation.Show();
        }

        /// <summary>Desplaza y desvanece el texto al mismo ritmo que los ingresos de Economía.</summary>
        public void Advance(float delta) => animation.Advance(delta);

        /// <summary>Se adapta el hueco al modelo asignado y se colocan sus puertos.</summary>
        void Bind(BlueprintModule module)
        {
            shown = module;
            BlueprintModel model = module.Model;
            body = bodies[(int)model.Kind];

            foreach (Image variant in bodies)
                variant.gameObject.SetActive(variant == body);

            label.text = Identifier(model);

            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i].gameObject.SetActive(i < model.Inputs.Count);

                if (i < model.Inputs.Count)
                    inputs[i].rectTransform.anchoredPosition = BlueprintLines.InputOffset(i, model.Inputs.Count);
            }

            output.gameObject.SetActive(model.Output != null);
            waste.gameObject.SetActive(model.Waste != null);
            animation.Hide();
        }

        /// <summary>Se actualiza el color de los módulos que tienen un ciclo de producción.</summary>
        void RefreshStatus()
        {
            if (!shown.HasCycle)
                return;

            body.color = ActivityColor(shown.Activity);
        }

        /// <summary>El listado y el plano identifican cada modelo con la misma abreviatura.</summary>
        internal static string Identifier(BlueprintModel model) => model.Kind switch
        {
            BlueprintModelKind.Source => GamePreferences.Translate("blueprint.source.short." + model.Output),
            BlueprintModelKind.Destination => model.DestinationLabel,
            BlueprintModelKind.Storage => GamePreferences.Translate("blueprint.storage.short"),
            _ => model.Id
        };

        /// <summary>El estado conserva sus colores en la vista alejada.</summary>
        internal static Color32 ActivityColor(BlueprintActivity activity) => activity switch
        {
            BlueprintActivity.Idle => IdleColor,
            BlueprintActivity.Running => ActiveColor,
            _ => BlockedColor
        };
    }
}
