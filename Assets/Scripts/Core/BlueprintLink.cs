using System;
using System.Runtime.Serialization;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Una conexión guarda los identificadores de ambos módulos y los puertos que une.</summary>
    [DataContract]
    public sealed class BlueprintLink
    {
        /// <summary>Identidad del módulo emisor.</summary>
        [DataMember(Name = "from")] public int FromId { get; private set; }
        /// <summary>Indica si el puerto emisor es el superior.</summary>
        [DataMember(Name = "waste", EmitDefaultValue = false)] public bool Waste { get; private set; }
        /// <summary>Identidad del módulo receptor.</summary>
        [DataMember(Name = "to")] public int ToId { get; private set; }
        /// <summary>Índice del puerto del material receptor.</summary>
        [DataMember(Name = "input")] public int Input { get; internal set; }
        /// <summary>Módulo que entrega el material.</summary>
        public BlueprintModule From { get; private set; }
        /// <summary>Módulo que recibe el material.</summary>
        public BlueprintModule To { get; private set; }

        /// <summary>Se guardan los identificadores y los puertos para reconstruir el enlace al cargar la partida.</summary>
        internal BlueprintLink(BlueprintModule from, bool waste, BlueprintModule to, int input)
        {
            FromId = from.Id;
            ToId = to.Id;
            Waste = waste;
            Input = input;
        }

        /// <summary>Se vincula el enlace con los módulos que entregan y reciben el material.</summary>
        internal void Resolve(BlueprintModule from, BlueprintModule to)
        {
            From = from;
            To = to;
            from.Outgoing.Add(this);
            to.Incoming.Add(this);
            from.RefreshWaitingActivity();
            to.RefreshWaitingActivity();
        }

        /// <summary>Transfiere las existencias del puerto según el espacio del receptor de este enlace.</summary>
        internal void Transfer()
        {
            bool source = From.Model.Kind == BlueprintModelKind.Source;
            int stock = source ? To.BufferCapacity : Waste ? From.WasteBuffer : From.OutputBuffer;

            if (To.Model.Kind == BlueprintModelKind.Destination)
            {
                if (Waste)
                    From.WasteBuffer = 0;
                else
                    From.OutputBuffer = 0;

                return;
            }

            int amount = Math.Min(stock, To.BufferCapacity - To.InputBuffer(Input));

            if (amount <= 0)
                return;

            To.AddInput(Input, amount);

            if (source)
                return;

            if (Waste)
                From.WasteBuffer -= amount;
            else
                From.OutputBuffer -= amount;
        }
    }
}
