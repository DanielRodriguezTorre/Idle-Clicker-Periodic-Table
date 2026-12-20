using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.Serialization;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Distribución, enlaces y existencias de un único elemento químico.</summary>
    [DataContract]
    public sealed class BlueprintPlan
    {
        /// <summary>Las 89 celdas de 112 unidades forman un plano de 9.968 unidades por lado.</summary>
        public const int CellRadius = 44;
        /// <summary>Identificador del elemento que se produce en este plano.</summary>
        [DataMember(Name = "element")] public string Element { get; private set; }
        /// <summary>Los módulos colocados se guardan con sus celdas y existencias.</summary>
        [DataMember(Name = "modules")] List<BlueprintModule> modules = new();
        /// <summary>Los enlaces se guardan en el orden en que se conectaron los puertos.</summary>
        [DataMember(Name = "links")] List<BlueprintLink> links = new();
        /// <summary>Indica si los contenedores ya se colocan a mano, al cargar un plano antiguo permite retirar los automáticos sin usar.</summary>
        [DataMember(Name = "manualDestinations", EmitDefaultValue = false)] bool manualDestinations = true;

        /// <summary>El índice de celdas permite encontrar cada módulo sin recorrer la lista.</summary>
        Dictionary<(int, int), BlueprintModule> cells;
        /// <summary>La cantidad instalada de cada modelo se descuenta del inventario fabricado.</summary>
        Dictionary<string, int> placed;
        /// <summary>El progreso de Ingeniería permite consultar las unidades fabricadas de cada modelo.</summary>
        ProductionResearchService research;
        /// <summary>La fuente de materia prima se conserva como referencia para centrar la vista.</summary>
        BlueprintModule source;
        /// <summary>El siguiente módulo recibe este identificador para que sus enlaces no dependan de la celda.</summary>
        int nextId;

        /// <summary>Conexiones en orden de colocación para el dibujo y la transferencia.</summary>
        public IReadOnlyList<BlueprintLink> Links => links;

        /// <summary>Fuente ilimitada a la que vuelve la vista al centrarla.</summary>
        public BlueprintModule Source => source;

        /// <summary>Se asigna el elemento del plano, los módulos y sus índices se preparan al restaurarlo.</summary>
        internal BlueprintPlan(string element) => Element = element;

        /// <summary>Se reconstruyen los índices y enlaces, se recupera la fuente y se adaptan los contenedores de planos antiguos.</summary>
        internal void Restore(ProductionResearchService progress)
        {
            research = progress;
            cells = new();
            placed = new(StringComparer.Ordinal);
            var byId = new Dictionary<int, BlueprintModule>();
            modules ??= new();
            links ??= new();
            nextId = 1;

            modules.RemoveAll(module => !RestoreModule(module, byId));
            BlueprintModel sourceModel = BlueprintCatalog.Find(Element + ".source");
            source = FindOrAddSource(sourceModel, byId);
            links.RemoveAll(link => !RestoreLink(link, byId));

            if (!manualDestinations)
            {
                RemoveUnusedLegacyDestinations();
                manualDestinations = true;
            }
        }

        /// <summary>Módulo de la celda, o valor nulo si está libre.</summary>
        public BlueprintModule At(int x, int y) => cells.GetValueOrDefault((x, y));

        /// <summary>Unidades disponibles del inventario de Ingeniería o del contenedor incluido con el plano.</summary>
        public int Available(string modelId)
        {
            BlueprintModel model = BlueprintCatalog.Find(modelId);

            if (model == null || model.Element != Element || model.Kind == BlueprintModelKind.Source)
                return 0;

            int total = model.Kind == BlueprintModelKind.Destination ? 1 : research.Count(modelId);
            return Math.Max(0, total - placed.GetValueOrDefault(modelId));
        }

        /// <summary>Comprueba el límite y la ocupación de una celda antes de soltar un módulo.</summary>
        public bool CanOccupy(int x, int y, BlueprintModule moving = null) =>
            Inside(x, y) && (!cells.TryGetValue((x, y), out var occupant) || occupant == moving);

        /// <summary>Instala una unidad del inventario y retorna el módulo colocado, si había espacio.</summary>
        public BlueprintModule Place(string modelId, int x, int y)
        {
            BlueprintModel model = BlueprintCatalog.Find(modelId);

            if (Available(modelId) == 0 || !CanOccupy(x, y))
                return null;

            BlueprintModule module = Add(model, x, y);
            placed[modelId] = placed.GetValueOrDefault(modelId) + 1;
            return module;
        }

        /// <summary>Solo cambia la celda, las conexiones y existencias se conservan al mover el módulo.</summary>
        public bool Move(BlueprintModule module, int x, int y)
        {
            if (!Owns(module) || module.IsFixed || !CanOccupy(x, y, module))
                return false;

            cells.Remove((module.X, module.Y));
            module.SetCell(x, y);
            cells.Add((x, y), module);
            return true;
        }

        /// <summary>Retira una unidad y la devuelve a las disponibles en el listado.</summary>
        public void Remove(BlueprintModule module)
        {
            if (!Owns(module) || module.IsFixed)
                return;

            Disconnect(module);
            cells.Remove((module.X, module.Y));
            modules.Remove(module);
            placed[module.ModelId]--;
        }

        /// <summary>Se vacían los búferes y el producto acumulado del depósito, sin retirar el módulo ni sus enlaces.</summary>
        public void Purge(BlueprintModule module)
        {
            if (Owns(module) && module.HasCycle)
                module.Purge();
        }

        /// <summary>Desconecta todas las líneas de un módulo sin modificar sus existencias.</summary>
        public void Disconnect(BlueprintModule module)
        {
            if (!Owns(module))
                return;

            links.RemoveAll(link =>
            {
                if (link.From != module && link.To != module)
                    return false;

                link.From.Outgoing.Remove(link);
                link.To.Incoming.Remove(link);
                link.From.RefreshWaitingActivity();
                link.To.RefreshWaitingActivity();
                return true;
            });
        }

        /// <summary>Comprueba ambos materiales, admite varias líneas por puerto y conserva la prioridad de conexión.</summary>
        public BlueprintConnectionResult Connect(BlueprintModule from, bool waste, BlueprintModule to, int input)
        {
            if (!Owns(from) || !Owns(to) || from == to || (uint)input >= to.Model.Inputs.Count)
                return BlueprintConnectionResult.Invalid;

            if (!Compatible(from, waste, to, input))
                return BlueprintConnectionResult.Incompatible;

            if (AlreadyConnected(from, waste, to, input))
                return BlueprintConnectionResult.Duplicate;

            var link = new BlueprintLink(from, waste, to, input);
            link.Resolve(from, to);
            links.Add(link);
            return BlueprintConnectionResult.Connected;
        }

        /// <summary>Unidades finales acumuladas en los depósitos de este plano.</summary>
        public BigInteger Stored()
        {
            BigInteger total = BigInteger.Zero;

            foreach (BlueprintModule module in modules)
                if (module.Model.Kind == BlueprintModelKind.Storage)
                    total += module.Stored;

            return total;
        }

        /// <summary>Se transfieren las existencias de los enlaces y después se procesa un ciclo de cada módulo.</summary>
        internal void Tick()
        {
            // Primero se transfieren las existencias, lo que se procese después viajará en el siguiente segundo.
            foreach (BlueprintLink link in links)
                link.Transfer();

            foreach (BlueprintModule module in modules)
                module.Process();
        }

        /// <summary>Se recupera un módulo válido y se registra en sus índices, los modelos desconocidos o las celdas e identificadores repetidos se descartan.</summary>
        bool RestoreModule(BlueprintModule module, Dictionary<int, BlueprintModule> byId)
        {
            BlueprintModel model = BlueprintCatalog.Find(module?.ModelId);

            if (model == null || model.Element != Element || module.Id < 1 || module.Id == int.MaxValue || !CanOccupy(module.X, module.Y) || !byId.TryAdd(module.Id, module))
                return false;

            module.Restore(model);
            cells.Add((module.X, module.Y), module);

            if (!module.IsFixed)
                placed[model.Id] = placed.GetValueOrDefault(model.Id) + 1;

            nextId = Math.Max(nextId, module.Id + 1);
            return true;
        }

        /// <summary>Se retiran los contenedores automáticos de planos antiguos que no reciben ningún enlace.</summary>
        void RemoveUnusedLegacyDestinations()
        {
            modules.RemoveAll(module =>
            {
                if (module.Model.Kind != BlueprintModelKind.Destination || module.Incoming.Count != 0)
                    return false;

                cells.Remove((module.X, module.Y));
                placed[module.ModelId]--;
                return true;
            });
        }

        /// <summary>Se reutiliza la fuente guardada o se coloca una nueva en el origen o en la primera celda libre, sin mover las instalaciones.</summary>
        BlueprintModule FindOrAddSource(BlueprintModel model, Dictionary<int, BlueprintModule> byId)
        {
            foreach (BlueprintModule module in modules)
                if (module.Model == model)
                    return module;

            if (CanOccupy(0, 0))
                return AddFixedAt(0, 0);

            // Si el centro ya está ocupado, se conserva la instalación que había allí.
            for (int row = -CellRadius; row <= CellRadius; row++)
                for (int col = -CellRadius; col <= CellRadius; col++)
                    if (CanOccupy(col, row))
                        return AddFixedAt(col, row);

            return null;

            /// <summary>Se coloca la fuente en la celda elegida y se registra su identificador para recuperar los enlaces.</summary>
            BlueprintModule AddFixedAt(int col, int row)
            {
                BlueprintModule module = Add(model, col, row);
                byId.Add(module.Id, module);
                return module;
            }
        }

        /// <summary>Se crea el módulo con un identificador nuevo y se registra en la celda y en la lista del plano.</summary>
        BlueprintModule Add(BlueprintModel model, int x, int y)
        {
            var module = new BlueprintModule(nextId++, model, x, y);
            cells.Add((x, y), module);
            modules.Add(module);
            return module;
        }

        /// <summary>Se recupera un enlace válido entre módulos conocidos y se adapta la entrada antigua de la purga de nitrógeno.</summary>
        static bool RestoreLink(BlueprintLink link, Dictionary<int, BlueprintModule> byId)
        {
            if (link == null || !byId.TryGetValue(link.FromId, out var from) || !byId.TryGetValue(link.ToId, out var to) || from == to)
                return false;

            // Los guardados anteriores mezclaban la purga del depósito y la del subenfriador en la tercera entrada.
            if (link.Waste && link.Input == 2 && from.ModelId == "N.storage" && to.ModelId == "N.R6")
                link.Input = 3;

            if (!Compatible(from, link.Waste, to, link.Input) || AlreadyConnected(from, link.Waste, to, link.Input))
                return false;

            link.Resolve(from, to);
            return true;
        }

        /// <summary>Comprueba si la celda está dentro del área de diseño.</summary>
        public static bool Inside(int x, int y) => x >= -CellRadius && x <= CellRadius && y >= -CellRadius && y <= CellRadius;

        /// <summary>Se comprueba que el módulo sea el que ocupa su celda en este plano.</summary>
        bool Owns(BlueprintModule module) => module != null && At(module.X, module.Y) == module;

        /// <summary>El material de la salida elegida tiene que coincidir con el que admite la entrada receptora.</summary>
        static bool Compatible(BlueprintModule from, bool waste, BlueprintModule to, int input) => to.Model.AcceptsInput(from.Model.OutputMaterial(waste), input);

        /// <summary>Se busca si esos mismos módulos y puertos ya están unidos para no repetir la conexión.</summary>
        static bool AlreadyConnected(BlueprintModule from, bool waste, BlueprintModule to, int input)
        {
            foreach (BlueprintLink link in from.Outgoing)
                if (link.Waste == waste && link.To == to && link.Input == input)
                    return true;

            return false;
        }
    }
}
