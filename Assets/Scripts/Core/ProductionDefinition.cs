namespace IdleClickerPeriodicTable.Core
{
    /// <summary>Los datos de cada investigación y de lo que permite desbloquear o fabricar.</summary>
    public sealed class ProductionDefinition
    {
        /// <summary>El identificador no cambia, sirve para guardar el progreso y enlazar los requisitos.</summary>
        public string Id { get; }

        /// <summary>El elemento de esta entrada, o un texto vacío si es una mejora de personal.</summary>
        public string Element { get; }

        /// <summary>Clave del nombre que se muestra en los listados.</summary>
        public string NameKey { get; }

        /// <summary>La investigación de producción que debe completarse antes, o un texto vacío si no necesita ninguna.</summary>
        public string Prerequisite { get; }

        /// <summary>El nivel de automatización que hace falta haber investigado.</summary>
        public int AutomationRequired { get; }

        /// <summary>La ciencia necesaria para descubrir la entrada, esa misma cantidad se gasta al investigarla.</summary>
        public long Science { get; }

        /// <summary>El coste base en ingenio, para fabricar una máquina o aplicar una mejora de personal.</summary>
        public long Ingenuity { get; }

        /// <summary>El coste base en dinero, para fabricar una máquina o aplicar una mejora de personal.</summary>
        public long Money { get; }

        /// <summary>La profesión que recibe esta mejora de personal, que solo se fabrica una vez.</summary>
        public StaffProfession Profession { get; }

        /// <summary>El nivel que aplica la mejora de personal, o cero si la entrada no es de personal.</summary>
        public int StaffLevel { get; }

        /// <summary>Indica si fabricar esta entrada sube el nivel de una profesión en lugar de añadir una máquina.</summary>
        public bool IsStaffUpgrade => Profession != StaffProfession.None;

        /// <summary>Indica si esta investigación permite fabricar una máquina.</summary>
        public bool HasMachine => Money != 0 && !IsStaffUpgrade;

        /// <summary>Se guardan los requisitos y costes de la investigación, junto con el modelo o la mejora que desbloquea.</summary>
        internal ProductionDefinition(string id, string element, string nameKey, string prerequisite, long science,
            long ingenuity = 0, long money = 0, int automationRequired = 0,
            StaffProfession profession = StaffProfession.None, int staffLevel = 0)
        {
            Id = id;
            Element = element;
            NameKey = nameKey;
            Prerequisite = prerequisite;
            Science = science;
            Ingenuity = ingenuity;
            Money = money;
            AutomationRequired = automationRequired;
            Profession = profession;
            StaffLevel = staffLevel;
        }
    }
}
