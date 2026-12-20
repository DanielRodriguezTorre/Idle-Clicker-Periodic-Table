using UnityEngine;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>El texto flotante de la escena o del prefab se anima cada vez que llega producción.</summary>
    internal struct FloatingProduction
    {
        /// <summary>Tiempo en segundos que tarda en desaparecer la cantidad producida.</summary>
        const float Duration = 0.9f;
        /// <summary>Distancia que sube el texto desde su posición inicial.</summary>
        const float Height = 35;
        /// <summary>El rectángulo del texto se desplaza durante la animación.</summary>
        readonly RectTransform rect;
        /// <summary>El grupo permite desvanecer el texto sin cambiar su color.</summary>
        readonly CanvasGroup group;
        /// <summary>Cada animación parte de la posición original del texto.</summary>
        readonly Vector2 origin;
        /// <summary>Segundos que quedan de la animación en curso.</summary>
        float remaining;

        /// <summary>Conserva el punto de salida definido en la escena.</summary>
        public FloatingProduction(RectTransform rect, CanvasGroup group)
        {
            this.rect = rect;
            this.group = group;
            origin = rect.anchoredPosition;
            remaining = 0;
            group.alpha = 0;
        }

        /// <summary>Reinicia la animación al llegar una nueva cantidad.</summary>
        public void Show()
        {
            remaining = Duration;
            Draw(0);
        }

        /// <summary>Oculta el texto al reasignar su módulo.</summary>
        public void Hide()
        {
            remaining = 0;
            group.alpha = 0;
        }

        /// <summary>Avanza solo cuando el texto está animándose.</summary>
        public void Advance(float delta)
        {
            if (remaining <= 0)
                return;

            remaining = Mathf.Max(0, remaining - delta);
            Draw(1 - remaining / Duration);
        }

        /// <summary>La altura y la opacidad se calculan a partir del avance de la animación.</summary>
        void Draw(float progress)
        {
            rect.anchoredPosition = origin + Vector2.up * (progress * Height);
            group.alpha = 1 - progress;
        }
    }
}
