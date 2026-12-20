using UnityEngine;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>Las opciones se eligen con los botones que ya trae la escena, sin crear desplegables al vuelo.</summary>
    public sealed class SettingsView : MonoBehaviour
    {
        /// <summary>Los bordes que marcan el idioma, el tamaño y la paleta elegidos.</summary>
        public Outline[] languageOutlines, sizeOutlines, colorOutlines;

        /// <summary>Estado y porcentaje de los dos canales en la escena de configuración.</summary>
        [SerializeField] LocalizedText musicState, effectsState, musicLevel, effectsLevel;

        /// <summary>Los extremos del intervalo deshabilitan el ajuste correspondiente.</summary>
        [SerializeField] Button musicDown, musicUp, effectsDown, effectsUp;

        /// <summary>Los ajustes se aplican al canal persistente sin reiniciar la canción.</summary>
        public void ToggleMusic()
        {
            GameAudio audio = GameSession.Instance.Audio;
            audio.SetMusic(!audio.MusicEnabled, audio.MusicVolume);
            RefreshAudio();
        }

        /// <summary>Activa o silencia los efectos conservando el porcentaje.</summary>
        public void ToggleEffects()
        {
            GameAudio audio = GameSession.Instance.Audio;
            audio.SetEffects(!audio.EffectsEnabled, audio.EffectsVolume);
            RefreshAudio();
        }

        /// <summary>Ajusta el volumen incluso si la música está pausada.</summary>
        /// <param name="delta">Variación en puntos porcentuales.</param>
        public void ChangeMusic(int delta)
        {
            GameAudio audio = GameSession.Instance.Audio;
            audio.SetMusic(audio.MusicEnabled, audio.MusicVolume + delta);
            RefreshAudio();
        }

        /// <summary>Ajusta el volumen de todos los efectos.</summary>
        /// <param name="delta">Variación en puntos porcentuales.</param>
        public void ChangeEffects(int delta)
        {
            GameAudio audio = GameSession.Instance.Audio;
            audio.SetEffects(audio.EffectsEnabled, audio.EffectsVolume + delta);
            RefreshAudio();
        }

        /// <summary>Al abrir las opciones recupera las preferencias de la sesión.</summary>
        void OnEnable()
        {
            GamePreferences.Changed += Refresh;
            Refresh();
            RefreshAudio();
        }

        /// <summary>Actualiza únicamente los controles de sonido.</summary>
        void RefreshAudio()
        {
            GameAudio audio = GameSession.Instance.Audio;
            musicState.SetLocalizedArguments(audio.MusicEnabled ? "settings.on" : "settings.off");
            effectsState.SetLocalizedArguments(audio.EffectsEnabled ? "settings.on" : "settings.off");
            musicLevel.SetArguments(audio.MusicVolume);
            effectsLevel.SetArguments(audio.EffectsVolume);
            musicDown.interactable = audio.MusicVolume > 0;
            musicUp.interactable = audio.MusicVolume < 100;
            effectsDown.interactable = audio.EffectsVolume > 0;
            effectsUp.interactable = audio.EffectsVolume < 100;
        }

        /// <summary>Desvincula la pantalla al volver al juego.</summary>
        void OnDisable() => GamePreferences.Changed -= Refresh;

        /// <summary>Se cambia el idioma, las pantallas abiertas se enteran del cambio y las siguientes usan el mismo.</summary>
        public void SetLanguage(int index) => GamePreferences.SetLanguage(index);

        /// <summary>Se elige si el texto se ve pequeño, normal o grande.</summary>
        public void SetTextSize(int index) => GamePreferences.SetTextSize(index);

        /// <summary>Se eligen los colores normales o una de las tres paletas alternativas.</summary>
        public void SetColorMode(int index) => GamePreferences.SetColorMode(index);

        /// <summary>Se marcan el idioma, el tamaño del texto y la paleta que están en uso.</summary>
        void Refresh()
        {
            Highlight(languageOutlines, GamePreferences.LanguageIndex);
            Highlight(sizeOutlines, GamePreferences.TextSizeIndex);
            Highlight(colorOutlines, GamePreferences.ColorMode);
        }

        /// <summary>Solo se muestra el borde de la opción seleccionada en el grupo.</summary>
        static void Highlight(Outline[] outlines, int selected)
        {
            // Solo queda encendido el borde de la opción seleccionada.
            for (int index = 0; index < outlines.Length; index++)
                outlines[index].enabled = index == selected;
        }
    }
}
