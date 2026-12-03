using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Resuelve y delega el cálculo de un concepto salarial a la estrategia registrada correspondiente.
/// </summary>
public class CalculadoraConceptoResolver
{
    private readonly IReadOnlyDictionary<TipoCalculoConcepto, ICalculadoraConcepto> _estrategias;

    public CalculadoraConceptoResolver(IEnumerable<ICalculadoraConcepto> estrategias)
    {
        if (estrategias is null)
            throw new DomainException("La colección de estrategias de cálculo es obligatoria.");

        var mapa = new Dictionary<TipoCalculoConcepto, ICalculadoraConcepto>();
        foreach (var estrategia in estrategias)
        {
            if (estrategia is null)
                throw new DomainException("Las estrategias de cálculo no pueden contener elementos nulos.");

            if (!mapa.TryAdd(estrategia.TipoSoportado, estrategia))
                throw new DomainException($"Ya existe una estrategia registrada para el tipo '{estrategia.TipoSoportado}'.");
        }

        _estrategias = mapa;
    }

    public decimal Calcular(decimal sueldoBase, ConceptoSalarial concepto)
    {
        if (concepto is null)
            throw new DomainException("El concepto salarial es obligatorio.");

        if (!_estrategias.TryGetValue(concepto.TipoCalculo, out var estrategia))
            throw new DomainException($"No existe una estrategia registrada para el tipo de cálculo '{concepto.TipoCalculo}'.");

        return estrategia.Calcular(sueldoBase, concepto);
    }
}
