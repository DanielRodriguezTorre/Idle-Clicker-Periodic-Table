using System.Collections.Generic;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Los materiales de cada modelo son identificadores compartidos entre sus puertos y las traducciones.</summary>
    public sealed class BlueprintModel
    {
        /// <summary>Se guardan el identificador, el elemento y los materiales que admite o entrega cada puerto del modelo.</summary>
        internal BlueprintModel(string id, string element, BlueprintModelKind kind, string output, string waste, params string[] inputs)
        {
            Id = id;
            Element = element;
            Kind = kind;
            Output = output;
            Waste = waste;
            Inputs = inputs;
        }

        /// <summary>Identificador estable del modelo en el guardado.</summary>
        public string Id { get; }
        /// <summary>El elemento al que pertenece este modelo.</summary>
        public string Element { get; }
        /// <summary>Regla aplicable a la transformación de materiales.</summary>
        public BlueprintModelKind Kind { get; }
        /// <summary>Material del puerto derecho, si el modelo lo tiene.</summary>
        public string Output { get; }
        /// <summary>Material del puerto superior, si el modelo lo tiene.</summary>
        public string Waste { get; }
        /// <summary>Abreviatura de un servicio fijo en el plano.</summary>
        public string DestinationLabel { get; internal set; }
        /// <summary>Materiales de los puertos izquierdos en su orden de presentación.</summary>
        public IReadOnlyList<string> Inputs { get; }
        /// <summary>Las fuentes y los contenedores tienen nombre propio, los modelos fabricados usan el de Ingeniería.</summary>
        public string NameKey => Kind switch
        {
            BlueprintModelKind.Source => "blueprint.source." + Output,
            BlueprintModelKind.Destination => "blueprint.container." + Inputs[0],
            _ => ProductionCatalog.Find(Id).NameKey
        };
        /// <summary>Devuelve el material de una salida del modelo.</summary>
        public string OutputMaterial(bool waste) => waste ? Waste : Output;

        /// <summary>Comprueba si el puerto indicado admite el material de una salida.</summary>
        public bool AcceptsInput(string material, int port) => (uint)port < Inputs.Count && Inputs[port] == material;

        /// <summary>Indica si al menos una entrada del modelo admite ese material.</summary>
        public bool AcceptsMaterial(string material)
        {
            for (int port = 0; port < Inputs.Count; port++)
                if (AcceptsInput(material, port))
                    return true;

            return false;
        }
    }
}
