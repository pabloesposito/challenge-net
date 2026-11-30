using ConsultasPlan.Models;

namespace ConsultasPlan.Services;

public enum ConsultaOperationResultType
{
    Success,
    NotFound,
    ValidationError
}

public sealed class ConsultaOperationResult
{
    private ConsultaOperationResult(
        ConsultaOperationResultType type,
        Consulta? consulta = null,
        string? mensaje = null,
        string? codigo = null)
    {
        Type = type;
        Consulta = consulta;
        Mensaje = mensaje;
        Codigo = codigo;
    }

    public ConsultaOperationResultType Type { get; }
    public Consulta? Consulta { get; }
    public string? Mensaje { get; }
    public string? Codigo { get; }
    public bool IsSuccess => Type == ConsultaOperationResultType.Success;

    public static ConsultaOperationResult Success(Consulta consulta) =>
        new(ConsultaOperationResultType.Success, consulta);

    public static ConsultaOperationResult NotFound(string mensaje) =>
        new(ConsultaOperationResultType.NotFound, mensaje: mensaje);

    public static ConsultaOperationResult ValidationError(string mensaje, string? codigo = null) =>
        new(ConsultaOperationResultType.ValidationError, mensaje: mensaje, codigo: codigo);
}
