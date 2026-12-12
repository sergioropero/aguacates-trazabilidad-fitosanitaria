namespace Aguacates.Domain.Lotes;

/// <summary>Lote de la finca con área fija. Las aplicaciones y la cosecha se hacen por lote.</summary>
public class Lote
{
    public string Codigo { get; private set; } = default!;
    public string FincaCodigo { get; private set; } = default!;
    public decimal AreaHa { get; private set; }

    private Lote() { }

    public Lote(string codigo, string fincaCodigo, decimal areaHa)
    {
        if (areaHa <= 0) throw new ArgumentOutOfRangeException(nameof(areaHa), "Area must be positive.");
        Codigo = codigo;
        FincaCodigo = fincaCodigo;
        AreaHa = areaHa;
    }
}
