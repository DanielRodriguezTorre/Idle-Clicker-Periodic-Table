using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>Se coloca delante del control para comprobar si está disponible antes de que se tramite la compra.</summary>
    public sealed class ControlFeedback : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, ISubmitHandler
    {
        /// <summary>Botón o casilla de la misma fila, asignado en el diseño.</summary>
        [SerializeField] Selectable control;

        /// <summary>La escala anterior a la primera pulsación se recupera al terminar el efecto.</summary>
        Vector3 original;
        /// <summary>La animación en curso se puede interrumpir al pulsar de nuevo o al ocultar el control.</summary>
        Coroutine pulse;

        /// <summary>El gesto empieza al presionar para que se vea incluso al cambiar de escena.</summary>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Animate();
        }

        /// <summary>Solo suenan clics completos, nunca un desplazamiento de la lista.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                PlayClick();
        }

        /// <summary>El teclado y el mando ofrecen la misma respuesta que el ratón.</summary>
        public void OnSubmit(BaseEventData eventData)
        {
            Animate();
            PlayClick();
        }

        /// <summary>El sonido indica si el control admite la pulsación, tanto con ratón como con teclado o mando.</summary>
        void PlayClick() => GameSession.Instance.Audio.Click(control.isActiveAndEnabled && control.IsInteractable());

        /// <summary>Reinicia el pulso sin acumular escala durante los clics rápidos.</summary>
        void Animate()
        {
            if (pulse == null)
                original = transform.localScale;
            else
                StopCoroutine(pulse);

            pulse = StartCoroutine(Pulse());
        }

        /// <summary>El lado mayor crece como máximo ocho unidades de interfaz, sin deformar el control.</summary>
        IEnumerator Pulse()
        {
            const float duration = 0.14f;
            const float growth = 8f;
            const float maxScaleIncrease = 0.035f;
            Rect rect = ((RectTransform)transform).rect;
            float longestSide = Mathf.Max(rect.width * Mathf.Abs(original.x), rect.height * Mathf.Abs(original.y));
            float scaleIncrease = Mathf.Min(maxScaleIncrease, growth / Mathf.Max(1f, longestSide));

            for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
            {
                transform.localScale = original * (1f + scaleIncrease * (1f - time / duration));
                yield return null;
            }

            transform.localScale = original;
            pulse = null;
        }

        /// <summary>Una fila ocultada al comprar debe reaparecer con su escala inicial.</summary>
        void OnDisable()
        {
            if (pulse == null)
                return;

            StopCoroutine(pulse);
            transform.localScale = original;
            pulse = null;
        }
    }
}
