using System;
using IdleClickerPeriodicTable.Core;
using IdleClickerPeriodicTable.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IdleClickerPeriodicTable
{
    /// <summary>La partida y su reloj se conservan al cambiar de pantalla, pero la interfaz no.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameSession : MonoBehaviour
    {
        /// <summary>La misma sesión para todas las pantallas.</summary>
        public static GameSession Instance { get; private set; }

        /// <summary>Los valores de producción y los costes del personal que se pueden ajustar desde el proyecto.</summary>
        public GameBalance balance;

        /// <summary>Canales de música y efectos compartidos por todas las escenas.</summary>
        [field: SerializeField] public GameAudio Audio { get; private set; }

        /// <summary>Cada cuántos segundos reales se guarda automáticamente mientras hay una partida en marcha.</summary>
        [Min(1)] public float autosaveSeconds = 30;

        /// <summary>Los datos que luego van al archivo de la partida.</summary>
        public GameState State { get; private set; }

        /// <summary>Quien hace las cuentas de los clics y la producción de esta partida.</summary>
        public EconomyService Economy { get; private set; }

        /// <summary>Aquí se llevan las cuentas de contratación, mantenimiento y producción del personal.</summary>
        public StaffService Staff { get; private set; }

        /// <summary>Aquí se llevan los descubrimientos, la investigación y la fabricación de automatizadores.</summary>
        public AutomationService Automation { get; private set; }

        /// <summary>Aquí se llevan los descubrimientos de los elementos, sus máquinas y las mejoras de personal.</summary>
        public ProductionResearchService ProductionResearch { get; private set; }

        /// <summary>Los planos siguen produciendo aunque esté abierta otra pantalla.</summary>
        public ProductionBlueprints Blueprints { get; private set; }

        /// <summary>Indica si hay una partida en marcha.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>Si el último guardado falló, la interfaz puede avisar sin parar la partida.</summary>
        public bool SaveFailed { get; private set; }

        /// <summary>Se avisa cuando cambian los datos, así los contadores no se refrescan en cada frame.</summary>
        public event Action Changed;

        /// <summary>Se avisa de cada segundo de producción para que salgan los textos flotantes.</summary>
        public event Action ProductionTick;

        /// <summary>Se avisa cuando aparece al menos un descubrimiento científico nuevo.</summary>
        public event Action NewScientificDiscoveries;

        /// <summary>El tiempo de simulación sobrante se conserva para el siguiente segundo de producción.</summary>
        double secondTimer;
        /// <summary>El guardado automático cuenta el tiempo real desde el último intervalo.</summary>
        float saveTimer;
        /// <summary>El aviso de descubrimiento queda pendiente hasta que una pantalla lo recoge.</summary>
        bool discoveryNoticePending;

        /// <summary>La referencia se limpia al entrar en Play, incluso si Unity no recarga el dominio.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSessionReference() => Instance = null;

        /// <summary>Se conserva una sola sesión entre escenas y se preparan el audio y los servicios de la partida.</summary>
        void Awake()
        {
            // Cada escena trae una sesión en su prefab, pero solo debe quedar la primera.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            GamePreferences.Load();
            Audio.Initialize();
            State = new();

            // Esto permite probar una pantalla directamente desde el editor sin pasar por Inicio.
            string sceneName = SceneManager.GetActiveScene().name;

            if (sceneName != "Inicio")
            {
                if (GameSaveStore.TryLoad(out GameState saved)) 
                {
                    State = saved;
                    GamePreferences.LoadStaffWork(State);
                }

                IsPlaying = sceneName != "Configuracion";
            }

            InitializeServices();
            discoveryNoticePending = CheckDiscoveries();
        }

        /// <summary>Al cambiar de partida se conectan todos los servicios al mismo estado.</summary>
        void InitializeServices()
        {
            Economy = new(State, balance);
            Staff = new(State, balance);
            Automation = new(State, balance);
            ProductionResearch = new(State);
            Blueprints = new(State, ProductionResearch);
        }

        /// <summary>Se procesan los segundos completos de simulación y se comprueba si toca guardar la partida.</summary>
        void Update()
        {
            if (!IsPlaying) 
                return;

            secondTimer += Time.deltaTime;

            // Si un frame tarda más de un segundo, se cobran todos los segundos completos pendientes.
            while (secondTimer >= 1)
            {
                secondTimer -= 1;
                // Primero entra el dinero de las máquinas, después se comprueba si alcanza para el personal.
                Economy.Tick();
                Staff.Tick();
                Blueprints.Tick();
                PublishChanges(CheckDiscoveries());

                ProductionTick?.Invoke();
            }

            // El guardado lleva su propio reloj: cambiar la velocidad del juego no cambia este intervalo.
            saveTimer += Time.unscaledDeltaTime;

            if (saveTimer < autosaveSeconds) 
                return;

            saveTimer = 0;
            Save();
        }

        /// <summary>Se empieza de cero y se comprueba que el guardado funciona antes de entrar en la partida.</summary>
        public bool NewGame()
        {
            State = new();
            InitializeServices();
            discoveryNoticePending = false;
            secondTimer = 0;
            saveTimer = 0;
            IsPlaying = true;

            if (Save()) 
                return true;

            // Si el guardado falla, la partida nueva no debe seguir corriendo en el menú.
            IsPlaying = false;
            return false;
        }

        /// <summary>Se retoma lo guardado tal cual, el tiempo con el juego cerrado no da producción extra.</summary>
        public bool ContinueGame()
        {
            if (!GameSaveStore.TryLoad(out GameState saved)) 
                return false;

            State = saved;
            GamePreferences.LoadStaffWork(State);
            InitializeServices();
            discoveryNoticePending = CheckDiscoveries();
            secondTimer = 0;
            saveTimer = 0;
            IsPlaying = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Se cobra el clic y se avisa a las pantallas para que actualicen sus números.</summary>
        public void Click()
        {
            if (!IsPlaying) 
                return;

            Economy.Click();
            Changed?.Invoke();
        }

        /// <summary>Se cambia el multiplicador de la partida activa y se avisa a las pantallas, sin tocar lo ya ganado.</summary>
        public void SetTestMultiplier(bool enabled)
        {
            if (!IsPlaying || State.testMultiplierEnabled == enabled)
                return;

            State.testMultiplierEnabled = enabled;
            Changed?.Invoke();
        }

        /// <summary>Se contrata un investigador si alcanza el dinero y se avisa a las pantallas del cambio.</summary>
        public void HireResearcher()
        {
            if (IsPlaying && Staff.HireResearcher()) 
                Changed?.Invoke();
        }

        /// <summary>Se contrata un ingeniero si alcanza el dinero y se avisa a las pantallas del cambio.</summary>
        public void HireEngineer()
        {
            if (IsPlaying && Staff.HireEngineer()) 
                Changed?.Invoke();
        }

        /// <summary>Se pausa o reanuda a los investigadores sin cambiar su cantidad ni su precio de contratación.</summary>
        /// <param name="working">Si es verdadero, los investigadores pueden cobrar y producir.</param>
        public void SetResearchersWorking(bool working)
        {
            bool paused = !working;

            if (!IsPlaying || State.researchersPaused == paused)
                return;

            State.researchersPaused = paused;
            Changed?.Invoke();
        }

        /// <summary>Se pausa o reanuda a los ingenieros sin afectar a los investigadores.</summary>
        /// <param name="working">Si es verdadero, los ingenieros pueden cobrar y producir.</param>
        public void SetEngineersWorking(bool working)
        {
            bool paused = !working;

            if (!IsPlaying || State.engineersPaused == paused)
                return;

            State.engineersPaused = paused;
            Changed?.Invoke();
        }

        /// <summary>Se investiga un automatizador disponible y se actualizan las pantallas si se ha podido pagar.</summary>
        public bool ResearchAutomation(int index)
        {
            if (!IsPlaying || !Automation.Research(index))
                return false;

            PublishChanges(ProductionResearch.CheckDiscoveries());
            return true;
        }

        /// <summary>Se completa la investigación de producción y se comprueba si permite descubrir algo más.</summary>
        public bool ResearchProduction(ProductionDefinition entry)
        {
            if (!IsPlaying || !ProductionResearch.Research(entry))
                return false;

            PublishChanges(ProductionResearch.CheckDiscoveries());
            return true;
        }

        /// <summary>Se fabrica una máquina o se aplica una mejora de personal ya investigada y se avisa a las pantallas.</summary>
        public void BuildProductionMachine(ProductionDefinition entry)
        {
            if (IsPlaying && ProductionResearch.Build(entry))
                PublishChanges(entry.IsStaffUpgrade && ProductionResearch.CheckDiscoveries());
        }

        /// <summary>Se usa | para revisar los dos catálogos, aunque el primero ya haya encontrado novedades.</summary>
        bool CheckDiscoveries() => Automation.CheckDiscoveries() | ProductionResearch.CheckDiscoveries();

        /// <summary>Se actualizan las pantallas y las novedades científicas se agrupan en un solo aviso.</summary>
        void PublishChanges(bool discovered)
        {
            discoveryNoticePending |= discovered;
            Changed?.Invoke();

            if (discovered)
                NewScientificDiscoveries?.Invoke();
        }

        /// <summary>Se compra una máquina ya investigada, pagando dinero e ingenio.</summary>
        public bool BuyAutomationMachine(int index)
        {
            if (!IsPlaying || !Automation.BuyMachine(index))
                return false;

            Changed?.Invoke();
            return true;
        }

        /// <summary>Se cobra y se aplica la mejora, después se avisa a las pantallas para que actualicen sus datos.</summary>
        /// <param name="index">Familia del automatizador, de cero a tres.</param>
        /// <param name="level">Nivel de producción que se quiere comprar.</param>
        public void BuyAutomationUpgrade(int index, int level)
        {
            if (IsPlaying && Automation.BuyUpgrade(index, level))
                Changed?.Invoke();
        }

        /// <summary>El aviso pendiente se entrega una sola vez a la pantalla activa, aunque haya cambiado la escena.</summary>
        public bool TakeDiscoveryNotice()
        {
            bool pending = discoveryNoticePending;
            discoveryNoticePending = false;
            return pending;
        }

        /// <summary>Solo se guarda si hay una partida en marcha, en el menú no hay nada que guardar.</summary>
        public bool Save()
        {
            if (!IsPlaying) 
                return true;

            SaveFailed = !GameSaveStore.TrySave(State);

            if (!SaveFailed)
                GamePreferences.SaveStaffWork(State);

            Changed?.Invoke();
            return !SaveFailed;
        }

        /// <summary>Antes de volver al inicio se guarda y se para la partida, si falla, no se cambia de pantalla.</summary>
        public bool ReturnToTitle()
        {
            if (!Save()) 
                return false;

            IsPlaying = false;
            return true;
        }

        /// <summary>Se intenta guardar la partida activa al cerrar el juego.</summary>
        void OnApplicationQuit() => Save();

        /// <summary>Se guarda la partida al entrar en pausa, sin repetir el guardado al volver.</summary>
        void OnApplicationPause(bool paused)
        {
            if (paused) 
                Save();
        }

        /// <summary>Solo se borra la referencia global si se destruye la sesión que la ocupa.</summary>
        void OnDestroy()
        {
            if (Instance == this) 
                Instance = null;
        }
    }
}
