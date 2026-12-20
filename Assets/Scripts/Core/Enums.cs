namespace IdleClickerPeriodicTable.Core
{
    /// <summary>La profesión que recibe una mejora de producción y mantenimiento.</summary>
    public enum StaffProfession
    {
        /// <summary>La entrada no mejora a ninguna profesión.</summary>
        None,
        /// <summary>La mejora se aplica al personal de Investigación.</summary>
        Research,
        /// <summary>La mejora se aplica al personal de Ingeniería.</summary>
        Engineering
    }

    /// <summary>El estado efectivo del último segundo de producción.</summary>
    public enum BlueprintActivity
    {
        /// <summary>El módulo está en reposo.</summary>
        Idle,
        /// <summary>Se ha procesado un lote en el último ciclo.</summary>
        Running,
        /// <summary>Falta material en alguna entrada para completar el lote.</summary>
        MissingInput,
        /// <summary>No queda espacio para el producto o el residuo.</summary>
        Full
    }

    /// <summary>El tipo de módulo decide si aporta, procesa, almacena o recibe material.</summary>
    public enum BlueprintModelKind
    {
        /// <summary>La fuente suministra material al plano.</summary>
        Source,
        /// <summary>La máquina transforma los materiales de entrada.</summary>
        Machine,
        /// <summary>El tratamiento procesa residuos.</summary>
        Treatment,
        /// <summary>El almacén acumula unidades del elemento.</summary>
        Storage,
        /// <summary>El destino recibe material al final de una línea.</summary>
        Destination
    }

    /// <summary>Resultado de intentar tender una línea desde una salida.</summary>
    public enum BlueprintConnectionResult
    {
        /// <summary>El enlace ya forma parte del plano.</summary>
        Connected,
        /// <summary>La entrada no admite el material de esa salida.</summary>
        Incompatible,
        /// <summary>Los dos puertos ya estaban unidos.</summary>
        Duplicate,
        /// <summary>No se puede crear el enlace con esos módulos o puertos.</summary>
        Invalid
    }
}
