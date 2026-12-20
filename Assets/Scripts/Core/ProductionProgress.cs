using System.Runtime.Serialization;

namespace IdleClickerPeriodicTable.Core
{
    /// <summary>El progreso de cada descubrimiento, tener una entrada aquí significa que ya fue descubierto.</summary>
    [DataContract]
    public sealed class ProductionProgress
    {
        /// <summary>Indica si ya se pagó la investigación de este descubrimiento.</summary>
        [DataMember] public bool researched;

        /// <summary>Cuántas unidades se han fabricado de este modelo.</summary>
        [DataMember] public int count;
    }
}
