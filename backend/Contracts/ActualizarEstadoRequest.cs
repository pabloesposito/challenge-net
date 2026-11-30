using ConsultasPlan.Models;

namespace ConsultasPlan.Contracts;

public sealed class ActualizarEstadoRequest
{
    public EstadoConsulta Estado { get; init; }
}
