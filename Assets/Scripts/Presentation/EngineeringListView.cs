using System;
using IdleClickerPeriodicTable.Core;
using UnityEngine;
using UnityEngine.UI;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>La fabricación y las mejoras comparten las filas que ya están preparadas en la escena.</summary>
    public sealed class EngineeringListView : MonoBehaviour
    {
        /// <summary>El botón y los textos de cada mejora, ya preparada en la lista.</summary>
        [Serializable]
        sealed class UpgradeRow
        {
            /// <summary>El botón permite comprar la mejora cuando se cumplen sus requisitos.</summary>
            public Button button;
            /// <summary>Los textos muestran el efecto de la mejora y lo que cuesta comprarla.</summary>
            public LocalizedText description, cost;
        }

        /// <summary>Cada fila permite fabricar un modelo base o aplicar una mejora de personal.</summary>
        [Serializable]
        sealed class ProductionRow
        {
            /// <summary>El identificador enlaza la fila con el catálogo y el progreso guardado.</summary>
            public string id;
            /// <summary>El botón fabrica una unidad del modelo o aplica la mejora de personal de esta fila.</summary>
            public Button button;
            /// <summary>Los textos muestran el nombre, la descripción, el coste y las unidades fabricadas del modelo.</summary>
            public LocalizedText name, description, cost, count;
            /// <summary>La entrada del catálogo se recupera por su identificador al activar la pantalla.</summary>
            [NonSerialized] public ProductionDefinition entry;
            /// <summary>Indica si los textos fijos del modelo ya se han preparado para no repetir el trabajo.</summary>
            [NonSerialized] public bool prepared;
            /// <summary>La última cantidad mostrada permite refrescar el contador solo cuando cambia.</summary>
            [NonSerialized] public int shownCount;
        }

        /// <summary>Las cuatro familias de automatizadores económicos tienen una fila cada una.</summary>
        const int MachineCount = 4;
        /// <summary>La lista de mejoras reúne todos los niveles comprables de las cuatro familias.</summary>
        const int UpgradeCount = MachineCount * AutomationService.UpgradesPerMachine;

        /// <summary>Las filas de los cuatro automatizadores económicos ya están preparadas en la escena.</summary>
        public GameObject[] rows;
        /// <summary>Cada botón permite fabricar una unidad de su familia de automatizadores.</summary>
        public Button[] buttons;

        /// <summary>Los textos con el coste, la producción y la cantidad de cada familia de automatizadores.</summary>
        public LocalizedText[] costs, descriptions, counts;

        /// <summary>Las mejoras de automatizadores van agrupadas por familia y nivel.</summary>
        [SerializeField] UpgradeRow[] upgrades;

        /// <summary>Los modelos de los cuatro elementos y las mejoras de personal comparten la misma lista.</summary>
        [SerializeField] ProductionRow[] productionRows;

        /// <summary>El menú de filtros queda fuera de la lista para que no se desplace con las filas.</summary>
        [SerializeField] GameObject filterMenu;
        /// <summary>El texto del selector muestra la categoría elegida en el idioma actual.</summary>
        [SerializeField] LocalizedText filterCaption;
        /// <summary>El botón recupera el foco al cerrar el menú.</summary>
        [SerializeField] Button filterButton;
        /// <summary>Las opciones siguen el orden de la escena: Todo, Economía y los cuatro elementos.</summary>
        [SerializeField] Button[] filterOptions;

        /// <summary>La lista vuelve al principio al cambiar la selección.</summary>
        [SerializeField] ScrollRect list;
        /// <summary>Se muestra cuando todavía no hay filas investigadas de la categoría elegida.</summary>
        [SerializeField] GameObject emptyMessage;

        /// <summary>Cero muestra todo, uno economía y el resto sigue el orden de los planos.</summary>
        int selectedFilter;
        /// <summary>Un valor nulo muestra todo. El texto vacío coincide con las mejoras de personal del catálogo.</summary>
        string elementFilter;

        /// <summary>La sesión aporta los datos de la partida y avisa cuando hay que refrescar las filas.</summary>
        GameSession session;

        /// <summary>Se prepara la lista y se escuchan los cambios de la sesión mientras la pantalla está activa.</summary>
        void OnEnable()
        {
            session = GameSession.Instance;
            PrepareAutomationUpgrades();

            foreach (ProductionRow row in productionRows)
                row.entry = ProductionCatalog.Find(row.id);

            session.Changed += Refresh;
            ApplyFilter(0);
        }

        /// <summary>Se deja de escuchar a la sesión al salir de la pantalla.</summary>
        void OnDisable()
        {
            if (session != null)
                session.Changed -= Refresh;
        }

        /// <summary>Al abrir el menú, el teclado y el mando parten de la opción actual.</summary>
        public void ToggleFilter()
        {
            filterMenu.SetActive(!filterMenu.activeSelf);
            (filterMenu.activeSelf ? filterOptions[selectedFilter] : filterButton).Select();
        }

        /// <summary>La selección solo cambia las filas visibles, conservando sus índices de compra.</summary>
        /// <param name="index">Posición de la opción en el desplegable.</param>
        public void ApplyFilter(int index)
        {
            if (filterMenu.activeSelf)
                ToggleFilter();

            selectedFilter = index;
            string key;

            if (index == 0)
            {
                elementFilter = null;
                key = "engineering.all";
            }
            else if (index == 1)
            {
                elementFilter = string.Empty;
                key = "nav.economy";
            }
            else
            {
                elementFilter = BlueprintCatalog.Elements[index - 2];
                key = "periodic_table.name." + elementFilter.ToLowerInvariant();
            }

            filterCaption.SetLocalizedArguments(key);
            Refresh();
            list.StopMovement();
            list.content.anchoredPosition = Vector2.zero;
        }

        /// <summary>Se compra una unidad del automatizador que corresponde al botón.</summary>
        public void Buy(int index)
        {
            if (session != null && index >= 0 && index < MachineCount)
                session.BuyAutomationMachine(index);
        }

        /// <summary>Se compra la mejora de automatización que corresponde al botón.</summary>
        public void BuyUpgrade(int slot)
        {
            if (session != null && slot >= 0 && slot < UpgradeCount)
                session.BuyAutomationUpgrade(slot / AutomationService.UpgradesPerMachine, AutomationUpgradeLevel(slot));
        }

        /// <summary>Se compra una unidad del modelo de producción que corresponde al botón.</summary>
        public void BuyProduction(int index)
        {
            if (session != null && index >= 0 && index < productionRows.Length && productionRows[index].entry is ProductionDefinition entry)
                session.BuildProductionMachine(entry);
        }

        /// <summary>Los textos de cada mejora de automatización muestran su producción y su precio.</summary>
        void PrepareAutomationUpgrades()
        {
            for (int slot = 0; slot < UpgradeCount; slot++)
            {
                int index = slot / AutomationService.UpgradesPerMachine;
                int level = AutomationUpgradeLevel(slot);
                long cost = session.Automation.UpgradeCost(index, level);
                upgrades[slot].description.SetLocalizedArguments($"machine.{index + 1}", level, session.Automation.MachineRate(index, level));
                upgrades[slot].cost.SetArguments(cost, cost);
            }
        }

        /// <summary>Se actualizan las filas de automatizadores y producción dentro de la misma lista.</summary>
        void Refresh()
        {
            bool showEconomy = string.IsNullOrEmpty(elementFilter);

            for (int index = 0; index < MachineCount; index++)
            {
                bool visible = showEconomy && index < session.State.researchLevel;
                SetVisible(rows[index], visible);

                if (!visible)
                    continue;

                long cost = session.Automation.MachineCost(index);
                costs[index].SetArguments(cost, cost);
                descriptions[index].SetArguments(session.Automation.MachineRate(index));
                counts[index].SetArguments(session.State.machines[index]);
                buttons[index].interactable = session.IsPlaying && session.Automation.CanBuyMachine(index);
            }

            RefreshAutomationUpgrades(showEconomy);
            bool hasAutomation = showEconomy && session.State.researchLevel > 0;
            bool hasProduction = RefreshProduction();
            SetVisible(emptyMessage, !hasAutomation && !hasProduction);
        }

        /// <summary>Aparecen las mejoras pendientes de las familias de automatizadores ya investigadas.</summary>
        /// <param name="showEconomy">Incluye automatizadores en Todo y Economía.</param>
        void RefreshAutomationUpgrades(bool showEconomy)
        {
            for (int slot = 0; slot < UpgradeCount; slot++)
            {
                int index = slot / AutomationService.UpgradesPerMachine;
                int level = AutomationUpgradeLevel(slot);
                Button button = upgrades[slot].button;
                bool visible = showEconomy && index < session.State.researchLevel && level > session.State.machineLevels[index];

                button.interactable = visible && session.IsPlaying && session.Automation.CanBuyUpgrade(index, level);
                SetVisible(button.gameObject, visible);
            }
        }

        /// <summary>Los modelos investigados muestran su cantidad y coste, las mejoras de personal desaparecen al aplicarlas.</summary>
        /// <returns>Si aparece algún modelo o mejora con el filtro actual.</returns>
        bool RefreshProduction()
        {
            bool hasRows = false;
            var research = session.ProductionResearch;

            foreach (ProductionRow row in productionRows)
            {
                var entry = row.entry;
                bool visible = entry != null && (elementFilter == null || entry.Element == elementFilter)
                    && research.IsResearched(entry.Id) && !research.IsStaffUpgradeApplied(entry);

                if (!visible)
                {
                    SetVisible(row.button.gameObject, false);
                    continue;
                }

                hasRows = true;

                if (entry.IsStaffUpgrade)
                {
                    RefreshStaffUpgrade(row);
                    continue;
                }

                bool firstDisplay = !row.prepared;

                if (firstDisplay)
                    PrepareProductionRow(row);

                int count = research.Count(entry.Id);

                if (firstDisplay || row.shownCount != count)
                {
                    row.shownCount = count;
                    row.count.SetArguments(count);
                }

                row.button.interactable = session.IsPlaying && research.CanBuild(entry);
                SetVisible(row.button.gameObject, true);
            }

            return hasRows;
        }

        /// <summary>La mejora de personal aparece hasta que se fabrica, con su coste fijo y sin contador de unidades.</summary>
        void RefreshStaffUpgrade(ProductionRow row)
        {
            if (!row.button.gameObject.activeSelf)
            {
                StaffUpgradeText.Apply(row.entry, row.name, row.description);
                row.cost.SetArguments(row.entry.Money, row.entry.Ingenuity);
                SetVisible(row.count.gameObject, false);
                SetVisible(row.button.gameObject, true);
            }

            row.button.interactable = session.IsPlaying && session.ProductionResearch.CanBuild(row.entry);
        }

        /// <summary>Los nombres y los costes fijos se preparan cuando el modelo aparece por primera vez.</summary>
        static void PrepareProductionRow(ProductionRow row)
        {
            row.prepared = true;
            row.name.key = row.entry.NameKey;
            row.name.Refresh();
            row.cost.SetArguments(row.entry.Money, row.entry.Ingenuity);
            row.description.SetLocalizedArguments("periodic_table.name." + row.entry.Element.ToLowerInvariant());
        }

        /// <summary>Se cambia la visibilidad de la fila solo si no coincide con la que se necesita.</summary>
        static void SetVisible(GameObject row, bool visible)
        {
            if (row.activeSelf != visible)
                row.SetActive(visible);
        }

        /// <summary>La posición dentro del grupo de mejoras se convierte en un nivel de automatización del dos al cinco.</summary>
        static int AutomationUpgradeLevel(int slot) => slot % AutomationService.UpgradesPerMachine + 2;
    }
}
