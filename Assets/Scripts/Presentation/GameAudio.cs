using UnityEngine;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>La sesión conserva ambos canales al navegar y aplica las preferencias incluso en Inicio.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        /// <summary>Fuentes independientes del prefab de sesión, sin reproducción automática.</summary>
        [SerializeField] AudioSource music, effects;

        /// <summary>La música de fondo se elige entre los temas asignados a la sesión.</summary>
        [SerializeField] AudioClip[] tracks;
        /// <summary>Sonidos de pulsación, rechazo, descubrimiento y celebración.</summary>
        [SerializeField] AudioClip click, error, discovery, success;

        /// <summary>El índice del último tema permite evitar repeticiones si hay más de uno. Antes del primero vale −1.</summary>
        int current = -1;

        /// <summary>La pausa conserva el punto de reproducción y el volumen elegido.</summary>
        public bool MusicEnabled { get; private set; }

        /// <summary>Silenciar los efectos conserva su volumen.</summary>
        public bool EffectsEnabled { get; private set; }

        /// <summary>Volumen de la música en porcentaje, incluso cuando está en pausa.</summary>
        public int MusicVolume { get; private set; }
        /// <summary>Porcentaje común a los cuatro efectos.</summary>
        public int EffectsVolume { get; private set; }

        /// <summary>Solo la sesión que sobrevive al cambio de escena inicia la reproducción.</summary>
        public void Initialize()
        {
            MusicEnabled = PlayerPrefs.GetInt("Audio.MusicEnabled", 1) != 0;
            EffectsEnabled = PlayerPrefs.GetInt("Audio.EffectsEnabled", 1) != 0;
            MusicVolume = Mathf.Clamp(PlayerPrefs.GetInt("Audio.MusicVolume", 50), 0, 100);
            EffectsVolume = Mathf.Clamp(PlayerPrefs.GetInt("Audio.EffectsVolume", 80), 0, 100);
            ApplyVolumes();
        }

        /// <summary>Al terminar un tema se elige otro al azar. Si solo hay uno, se repite.</summary>
        void Update()
        {
            if (!MusicEnabled || music.isPlaying || tracks.Length == 0)
                return;

            current = current < 0 ? Random.Range(0, tracks.Length)
                : (current + Random.Range(1, tracks.Length)) % tracks.Length;
            music.clip = tracks[current];
            music.Play();
        }

        /// <summary>Se ajusta la música y se guarda el cambio aunque no haya una partida abierta.</summary>
        public void SetMusic(bool active, int volume)
        {
            if (MusicEnabled != active)
            {
                if (active)
                    music.UnPause();
                else
                    music.Pause();
            }

            MusicEnabled = active;
            MusicVolume = Mathf.Clamp(volume, 0, 100);
            Save();
        }

        /// <summary>Al volver a activar los efectos se confirma la pulsación que empezó en silencio.</summary>
        public void SetEffects(bool active, int volume)
        {
            bool restored = !EffectsEnabled && active;
            EffectsEnabled = active;
            EffectsVolume = Mathf.Clamp(volume, 0, 100);
            Save();

            if (restored)
                Click();
        }

        /// <summary>Los ajustes de audio son comunes a todas las partidas.</summary>
        void Save()
        {
            ApplyVolumes();
            PlayerPrefs.SetInt("Audio.MusicEnabled", MusicEnabled ? 1 : 0);
            PlayerPrefs.SetInt("Audio.EffectsEnabled", EffectsEnabled ? 1 : 0);
            PlayerPrefs.SetInt("Audio.MusicVolume", MusicVolume);
            PlayerPrefs.SetInt("Audio.EffectsVolume", EffectsVolume);
            PlayerPrefs.Save();
        }

        /// <summary>La fuente aplica el nivel también a los efectos que siguen sonando.</summary>
        void ApplyVolumes()
        {
            music.volume = MusicVolume / 100f;
            effects.volume = EffectsVolume / 100f;
            effects.mute = !EffectsEnabled;
        }

        /// <summary>Confirma una interacción o indica que el juego la ha rechazado.</summary>
        /// <param name="accepted">Si la acción está disponible y es válida.</param>
        public void Click(bool accepted = true) => Play(accepted ? click : error);

        /// <summary>Acompaña la aparición del aviso científico.</summary>
        public void Discovery() => Play(discovery);

        /// <summary>Acompaña el comienzo del confeti.</summary>
        public void Celebrate() => Play(success);

        /// <summary>Los clics rápidos no interrumpen los avisos que aún se oyen.</summary>
        void Play(AudioClip clip)
        {
            if (EffectsEnabled && EffectsVolume > 0)
                effects.PlayOneShot(clip);
        }
    }
}
