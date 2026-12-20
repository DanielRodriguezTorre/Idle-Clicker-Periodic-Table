using System;
using System.Collections.Generic;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Aquí se llevan los descubrimientos de los elementos, sus modelos y las mejoras de personal.</summary>
    public sealed class ProductionResearchService
    {
        /// <summary>La partida conserva los recursos, los niveles de personal y las unidades fabricadas.</summary>
        readonly GameState state;
        /// <summary>El progreso por identificador permite consultar lo descubierto, lo investigado y lo fabricado.</summary>
        readonly Dictionary<string, ProductionProgress> progress;

        /// <summary>Se retoma el progreso guardado o se crea si la partida es anterior a este catálogo.</summary>
        public ProductionResearchService(GameState state)
        {
            this.state = state;
            progress = state.productionProgress ??= new(StringComparer.Ordinal);
        }

        /// <summary>Se descubren las entradas cuando alcanzan la ciencia y los requisitos, gastar recursos no borra lo descubierto.</summary>
        public bool CheckDiscoveries()
        {
            bool changed = false;

            foreach (ProductionDefinition entry in ProductionCatalog.Entries)
            {
                if (IsDiscovered(entry.Id) || state.science < entry.Science || state.researchLevel < entry.AutomationRequired)
                    continue;

                if (entry.Prerequisite.Length > 0 && !IsResearched(entry.Prerequisite))
                    continue;

                if (entry.IsStaffUpgrade && !IsNextStaffUpgrade(entry))
                    continue;

                progress.Add(entry.Id, new());
                changed = true;
            }

            return changed;
        }

        /// <summary>La entrada ya se puede mostrar al descubrirla, aunque todavía no se haya pagado la investigación.</summary>
        public bool IsDiscovered(string id) => progress.ContainsKey(id);

        /// <summary>Indica si ya se pagó la investigación.</summary>
        public bool IsResearched(string id) => progress.TryGetValue(id, out var item) && item.researched;

        /// <summary>Cuántas unidades de este modelo se han fabricado.</summary>
        public int Count(string id) => progress.TryGetValue(id, out var item) ? item.count : 0;

        /// <summary>Solo se puede pagar una investigación ya descubierta y pendiente.</summary>
        public bool CanResearch(ProductionDefinition entry) => progress.TryGetValue(entry.Id, out var item) && !item.researched && state.science >= entry.Science;

        /// <summary>Se cobra la ciencia y la entrada queda investigada.</summary>
        public bool Research(ProductionDefinition entry)
        {
            if (!CanResearch(entry))
                return false;

            state.science -= entry.Science;
            progress[entry.Id].researched = true;
            return true;
        }

        /// <summary>Se puede fabricar si la entrada está investigada y alcanzan ambos recursos, las mejoras de personal van en orden.</summary>
        public bool CanBuild(ProductionDefinition entry)
        {
            if (!progress.TryGetValue(entry.Id, out var item) || !item.researched)
                return false;

            bool available = entry.IsStaffUpgrade ? IsNextStaffUpgrade(entry) : entry.HasMachine && item.count < int.MaxValue;
            return available && CanPay(entry);
        }

        /// <summary>Se cobra el coste fijo y se añade una unidad fabricada o se aplica el siguiente nivel de la profesión.</summary>
        public bool Build(ProductionDefinition entry)
        {
            if (!CanBuild(entry))
                return false;

            Pay(entry);

            if (entry.IsStaffUpgrade)
                state.ApplyStaffLevel(entry.Profession, entry.StaffLevel);
            else
                progress[entry.Id].count++;

            return true;
        }

        /// <summary>La mejora de personal deja de aparecer en Ingeniería cuando ya está aplicada.</summary>
        public bool IsStaffUpgradeApplied(ProductionDefinition entry) => entry.IsStaffUpgrade && StaffLevel(entry.Profession) >= entry.StaffLevel;

        /// <summary>El nivel de la mejora tiene que ser el siguiente al que ya usa la profesión.</summary>
        bool IsNextStaffUpgrade(ProductionDefinition entry) => StaffLevel(entry.Profession) + 1 == entry.StaffLevel;

        /// <summary>Se consulta el nivel de Investigación o de Ingeniería para comprobar el orden de sus mejoras.</summary>
        int StaffLevel(StaffProfession profession) => profession == StaffProfession.Research ? state.ResearchStaffLevel : state.EngineeringStaffLevel;

        /// <summary>El dinero y el ingenio tienen que alcanzar a la vez para pagar el coste completo de fabricación.</summary>
        bool CanPay(ProductionDefinition entry) => state.money >= entry.Money && state.ingenuity >= entry.Ingenuity;

        /// <summary>Se descuentan el dinero y el ingenio de la fabricación, después de comprobar que se puede pagar.</summary>
        void Pay(ProductionDefinition entry)
        {
            state.money -= entry.Money;
            state.ingenuity -= entry.Ingenuity;
        }
    }
}
