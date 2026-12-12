namespace Aguacates.Domain.Lotes;

/// <summary>Farm plot with a fixed area. Applications and harvests are done per plot.</summary>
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
