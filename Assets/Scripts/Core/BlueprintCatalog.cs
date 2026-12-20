using System;
using System.Collections.Generic;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Las recetas de los cuatro planos y sus materiales de juego.</summary>
    public static class BlueprintCatalog
    {
        /// <summary>Orden de los planos en el selector y en el objetivo de partida.</summary>
        public static IReadOnlyList<string> Elements { get; } = Array.AsReadOnly(new[] { "H", "O", "N", "S" });

        /// <summary>El índice por identificador permite encontrar cada modelo sin recorrer todo el catálogo.</summary>
        static readonly Dictionary<string, BlueprintModel> Models = new(StringComparer.Ordinal);
        /// <summary>Los modelos se agrupan por elemento y conservan el orden en que se añaden.</summary>
        static readonly Dictionary<string, List<BlueprintModel>> ByElement = new(StringComparer.Ordinal);

        /// <summary>Se preparan las fuentes, las cadenas de máquinas, los depósitos y los tratamientos de los cuatro elementos.</summary>
        static BlueprintCatalog()
        {
            Source("H", "water");
            Step("H1", "water", "screened_water", "screenings");
            Step("H2", "screened_water", "deionized_water", "brine");
            Step("H3", "deionized_water", "wet_h", "wet_o");
            Step("H4", "wet_h", "separated_h", "condensate");
            Step("H5", "separated_h", "dry_h", "regeneration_water");
            Store("H", "dry_h", "h_purge");
            Treat("H.R1", "sorted_solids", "screening_reject", "screenings");
            Treat("H.R2", "treated_liquid", "liquid_reject", "brine", "condensate", "regeneration_water");
            Treat("H.R3", "treated_o", "treated_condensate", "wet_o");
            Treat("H.R4", "treated_h", "h_reject", "h_purge");

            Source("O", "water");
            Step("O1", "water", "prefiltered_water", "backwash");
            Step("O2", "prefiltered_water", "deionized_water", "brine");
            Step("O3", "deionized_water", "alkaline_o", "wet_h");
            Step("O4", "alkaline_o", "separated_o", "alkaline_condensate");
            Step("O5", "separated_o", "dry_o", "regeneration_water");
            Step("O6", "dry_o", "compressed_o", "o_purge");
            Store("O", "compressed_o", "o_purge");
            Treat("O.R1", "sorted_solids", "screening_reject", "backwash");
            Treat("O.R2", "treated_liquid", "liquid_reject", "brine", "alkaline_condensate", "regeneration_water");
            Treat("O.R4", "treated_h", "h_reject", "wet_h");
            Treat("O.R8", "treated_o", "o_reject", "o_purge");

            Source("N", "air");
            Step("N1", "air", "filtered_air", "filter_dust");
            Step("N2", "filtered_air", "wet_air", "condensate");
            Step("N3", "wet_air", "pure_air", "desorbate");
            Step("N4", "pure_air", "cooled_air", "heat");
            Step("N5", "cooled_air", "liquid_air", "heat");
            Step("N6", "liquid_air", "liquid_n", "rich_o");
            Step("N7", "liquid_n", "subcooled_n", "evaporated_n");
            Store("N", "subcooled_n", "stored_n_purge");
            Treat("N.R1", "sorted_solids", "screening_reject", "filter_dust");
            Treat("N.R2", "treated_liquid", "liquid_reject", "condensate");
            Treat("N.R5", "removed_heat", "cooling_reject", "heat");
            Treat("N.R6", "treated_gas", "gas_reject", "desorbate", "rich_o", "evaporated_n", "stored_n_purge");

            Source("S", "rock");
            Step("S1", "rock", "raw_s", "waste_rock");
            Step("S2", "raw_s", "crushed_s", "dry_fines");
            Step("S3", "crushed_s", "hot_slurry", "purge_steam");
            Step("S4", "hot_slurry", "cooled_slurry", "heat");
            Step("S5", "cooled_slurry", "flotation_slurry", "wet_fines");
            Step("S6", "flotation_slurry", "concentrated_s", "tailings");
            Step("S7", "concentrated_s", "molten_s", "process_water");
            Step("S8", "molten_s", "granular_s", "filter_cake");
            Store("S", "granular_s", "loading_fines");
            Treat("S.R1", "sorted_solids", "screening_reject", "waste_rock", "dry_fines", "loading_fines");
            Treat("S.R2", "treated_liquid", "liquid_reject", "purge_steam", "process_water");
            Treat("S.R5", "removed_heat", "cooling_reject", "heat");
            Treat("S.R7", "drained_solids", "filtrate", "wet_fines", "tailings", "filter_cake");
        }

        /// <summary>Los modelos del plano se ordenan con la fuente y la cadena principal primero.</summary>
        public static IReadOnlyList<BlueprintModel> ForElement(string element) => element != null && ByElement.TryGetValue(element, out var models) ? models : Array.Empty<BlueprintModel>();

        /// <summary>Se busca el modelo por su identificador, si no existe se devuelve un valor nulo.</summary>
        public static BlueprintModel Find(string id) => id != null && Models.TryGetValue(id, out var model) ? model : null;

        /// <summary>Se añade la fuente que aporta la materia prima del elemento, sin entradas ni residuos.</summary>
        static void Source(string element, string material) => Add(new(element + ".source", element, BlueprintModelKind.Source, material, null));

        /// <summary>Se añade una máquina de la cadena principal con su material de entrada, su producto y su residuo.</summary>
        static void Step(string id, string input, string output, string waste) => Add(new(id, ProductionCatalog.Find(id).Element, BlueprintModelKind.Machine, output, waste, input));

        /// <summary>Se añade el depósito que acumula el producto final del elemento y entrega su residuo por el puerto superior.</summary>
        static void Store(string element, string input, string waste) => Add(new(element + ".storage", element, BlueprintModelKind.Storage, null, waste, input));

        /// <summary>Se añade un tratamiento con sus entradas y se preparan los contenedores para su producto y su residuo.</summary>
        static void Treat(string id, string output, string waste, params string[] inputs)
        {
            string element = ProductionCatalog.Find(id).Element;
            Add(new(id, element, BlueprintModelKind.Treatment, output, waste, inputs));
            Destination(element, output);
            Destination(element, waste);
        }

        /// <summary>Se añade un único contenedor por material y elemento, con una abreviatura numerada para identificarlo en el plano.</summary>
        static void Destination(string element, string material)
        {
            string id = element + ".destination." + material;

            if (Models.ContainsKey(id))
                return;

            int number = 1;

            foreach (BlueprintModel model in ByElement[element])
                if (model.Kind == BlueprintModelKind.Destination)
                    number++;

            Add(new(id, element, BlueprintModelKind.Destination, null, null, material)
            {
                DestinationLabel = "C" + number
            });
        }

        /// <summary>El modelo queda registrado por su identificador y se añade al listado de su elemento.</summary>
        static void Add(BlueprintModel model)
        {
            Models.Add(model.Id, model);

            if (!ByElement.TryGetValue(model.Element, out var models))
            {
                models = new();
                ByElement.Add(model.Element, models);
            }

            models.Add(model);
        }
    }
}
