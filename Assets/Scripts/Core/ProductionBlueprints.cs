namespace IdleClickerPeriodicTable.Core
{
    /// <summary>La sesión actualiza todos los planos aunque la escena de Producción esté cerrada.</summary>
    public sealed class ProductionBlueprints
    {
        /// <summary>La partida conserva los planos y sus existencias entre sesiones.</summary>
        readonly GameState state;
        /// <summary>La investigación determina qué elementos y modelos están disponibles.</summary>
        readonly ProductionResearchService research;

        /// <summary>Los planos guardados se conectan con las unidades fabricadas en Ingeniería y con sus materiales.</summary>
        public ProductionBlueprints(GameState state, ProductionResearchService research)
        {
            this.state = state;
            this.research = research;
            state.blueprints ??= new();
            state.blueprints.RemoveAll(plan => plan == null || BlueprintCatalog.ForElement(plan.Element).Count == 0);

            foreach (BlueprintPlan plan in state.blueprints)
                plan.Restore(research);
        }

        /// <summary>Último plano consultado en esta partida.</summary>
        public string SelectedElement => state.selectedProductionElement;

        /// <summary>Recupera el montaje guardado o inicia el plano con su fuente.</summary>
        public BlueprintPlan Select(string element)
        {
            if (BlueprintCatalog.ForElement(element).Count == 0 || !research.IsResearched(element))
                return null;

            state.selectedProductionElement = element;

            foreach (BlueprintPlan plan in state.blueprints)
                if (plan.Element == element)
                    return plan;

            var newPlan = new BlueprintPlan(element);
            newPlan.Restore(research);
            state.blueprints.Add(newPlan);
            return newPlan;
        }

        /// <summary>Transfiere y procesa cada plano de la partida durante un segundo.</summary>
        public void Tick()
        {
            foreach (BlueprintPlan plan in state.blueprints)
                plan.Tick();
        }

        /// <summary>Comprueba el objetivo simultáneo de almacenamiento de los cuatro elementos.</summary>
        public bool GoalReached
        {
            get
            {
                int complete = 0;

                foreach (BlueprintPlan plan in state.blueprints)
                    if (plan.Stored() >= 100)
                        complete++;

                return complete == BlueprintCatalog.Elements.Count;
            }
        }
    }
}
