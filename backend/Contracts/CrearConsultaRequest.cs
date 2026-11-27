using ConsultasPlan.Models;

namespace ConsultasPlan.Contracts;

public sealed class CrearConsultaRequest
{
    public int? AfiliadoId { get; init; }
    public int? ProfesionalId { get; init; }
    public DateTime? FechaHora { get; init; }
    public ModalidadConsulta? Modalidad { get; init; }
    public string? Motivo { get; init; }
}
