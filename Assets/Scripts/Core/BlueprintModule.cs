using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.Serialization;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Un módulo colocado y las cantidades que guarda entre segundos de producción.</summary>
    [DataContract]
    public sealed class BlueprintModule
    {
        /// <summary>Cada búfer admite hasta diez unidades al recibir material nuevo.</summary>
        const int BaseBufferCapacity = 10;
        /// <summary>Al cargar una partida antigua se conservan hasta cuarenta unidades por búfer.</summary>
        const int LegacyBufferCapacity = 40;

        /// <summary>Identidad que conservan las conexiones al mover el módulo.</summary>
        [DataMember(Name = "id")] public int Id { get; private set; }
        /// <summary>El identificador del modelo permite recuperar sus puertos al cargar la partida.</summary>
        [DataMember(Name = "model")] public string ModelId { get; private set; }
        /// <summary>Columna respecto de la fuente.</summary>
        [DataMember(Name = "x")] public int X { get; private set; }
        /// <summary>Fila respecto de la fuente.</summary>
        [DataMember(Name = "y")] public int Y { get; private set; }
        /// <summary>Existencias de cada puerto izquierdo.</summary>
        [DataMember(Name = "inputs")] int[] inputs;
        /// <summary>Existencias pendientes en el puerto derecho.</summary>
        [DataMember(Name = "output")] public int OutputBuffer { get; internal set; }
        /// <summary>Existencias pendientes en el puerto superior.</summary>
        [DataMember(Name = "waste")] public int WasteBuffer { get; internal set; }
        /// <summary>Producto final acumulado sin límite fijo de capacidad.</summary>
        public BigInteger Stored { get; private set; }

        /// <summary>El total se conserva como texto decimal y admite los números de guardados anteriores.</summary>
        [DataMember(Name = "stored", EmitDefaultValue = false)]
        string SavedStored
        {
            get => Stored.IsZero ? null : Stored.ToString(CultureInfo.InvariantCulture);
            set => Stored = value == null ? BigInteger.Zero : BigInteger.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        /// <summary>Los puertos y la regla de proceso se resuelven desde el catálogo.</summary>
        public BlueprintModel Model { get; private set; }
        /// <summary>Estado operativo que se muestra en el plano.</summary>
        public BlueprintActivity Activity { get; private set; }
        /// <summary>Unidades útiles generadas en el último ciclo, incluidas las almacenadas.</summary>
        public int Produced { get; private set; }
        /// <summary>Las máquinas, los tratamientos y los depósitos procesan un lote como máximo cada segundo.</summary>
        public const int CyclesPerSecond = 1;
        /// <summary>Cada búfer admite diez unidades, el producto final almacenado no tiene ese límite.</summary>
        public int BufferCapacity => BaseBufferCapacity;
        /// <summary>La fuente de materia prima permanece en su casilla inicial.</summary>
        public bool IsFixed => Model.Kind == BlueprintModelKind.Source;
        /// <summary>Las máquinas, tratamientos y depósitos procesan materiales en cada ciclo.</summary>
        public bool HasCycle => !IsFixed && Model.Kind != BlueprintModelKind.Destination;
        /// <summary>Estos enlaces traen material a las entradas del módulo.</summary>
        internal List<BlueprintLink> Incoming { get; private set; } = new();
        /// <summary>Estos enlaces reparten el producto y los residuos entre otros módulos.</summary>
        internal List<BlueprintLink> Outgoing { get; private set; } = new();
        /// <summary>Un módulo sin enlaces queda en reposo en vez de indicar que le falta material.</summary>
        BlueprintActivity WaitingActivity => Incoming.Count + Outgoing.Count == 0 ? BlueprintActivity.Idle : BlueprintActivity.MissingInput;

        /// <summary>Se crea el módulo en la celda elegida con las entradas que necesita su modelo.</summary>
        internal BlueprintModule(int id, BlueprintModel model, int x, int y)
        {
            Id = id;
            ModelId = model.Id;
            SetCell(x, y);
            Restore(model);
        }

        /// <summary>Se preparan las listas de enlaces porque el deserializador no llama al constructor.</summary>
        [OnDeserializing]
        void Prepare(StreamingContext context)
        {
            Incoming = new();
            Outgoing = new();
        }

        /// <summary>Cantidad de material que queda en el búfer de la entrada indicada.</summary>
        public int InputBuffer(int port) => inputs[port];

        /// <summary>Se ajustan las entradas al modelo actual y se recuperan las existencias dentro de los límites de carga.</summary>
        internal void Restore(BlueprintModel model)
        {
            Model = model;
            Array.Resize(ref inputs, model.Inputs.Count);

            // Los búferes antiguos conservan hasta cuarenta unidades, aunque ahora solo quepan diez al rellenarlos.
            for (int i = 0; i < inputs.Length; i++)
                inputs[i] = Math.Clamp(inputs[i], 0, LegacyBufferCapacity);

            OutputBuffer = Math.Clamp(OutputBuffer, 0, LegacyBufferCapacity);
            WasteBuffer = Math.Clamp(WasteBuffer, 0, LegacyBufferCapacity);
        }

        /// <summary>Se actualizan las coordenadas del módulo en la cuadrícula.</summary>
        internal void SetCell(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Se suma el material entregado al búfer del puerto indicado.</summary>
        internal void AddInput(int port, int amount) => inputs[port] += amount;

        /// <summary>Se vacían las reservas y los búferes y se restablece el estado de espera.</summary>
        internal void Purge()
        {
            Array.Clear(inputs, 0, inputs.Length);
            Stored = BigInteger.Zero;
            OutputBuffer = WasteBuffer = Produced = 0;
            Activity = WaitingActivity;
        }

        /// <summary>Al editar un enlace se actualiza la espera sin borrar lo que ocurrió en el ciclo anterior.</summary>
        internal void RefreshWaitingActivity()
        {
            if (HasCycle && (Activity is BlueprintActivity.Idle or BlueprintActivity.MissingInput))
                Activity = WaitingActivity;
        }

        /// <summary>Se consume una unidad de cada entrada si todas tienen material y las salidas admiten el lote completo.</summary>
        internal void Process()
        {
            if (!HasCycle)
                return;

            Produced = 0;
            bool storage = Model.Kind == BlueprintModelKind.Storage;
            int space = BufferCapacity - WasteBuffer;

            if (!storage)
                space = Math.Min(space, BufferCapacity - OutputBuffer);

            if (space <= 0)
            {
                Activity = BlueprintActivity.Full;
                return;
            }

            foreach (int input in inputs)
                if (input == 0)
                {
                    Activity = WaitingActivity;
                    return;
                }

            for (int i = 0; i < inputs.Length; i++)
                inputs[i]--;

            if (storage)
                Stored++;
            else
                OutputBuffer++;

            WasteBuffer++;
            Produced = 1;
            Activity = BlueprintActivity.Running;
        }
    }
}
