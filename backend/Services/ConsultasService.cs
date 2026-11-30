using ConsultasPlan.Contracts;
using ConsultasPlan.Data;
using ConsultasPlan.Helpers;
using ConsultasPlan.Models;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Services;

public sealed class ConsultasService
{
    private const string EspecialidadNutricion = "Nutrición";
    private const int CupoAnualNutricion = 6;

    private readonly AppDbContext _context;

    public ConsultasService(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Consulta>> GetAllAsync() =>
        _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .ToListAsync();

    public Task<Consulta?> GetByIdAsync(int id) =>
        _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);

    public async Task<ConsultaOperationResult> CrearAsync(CrearConsultaRequest request)
    {
        if (request.AfiliadoId is null or <= 0 ||
            request.ProfesionalId is null or <= 0 ||
            request.FechaHora is null ||
            request.Modalidad is null)
        {
            return ConsultaOperationResult.ValidationError("Los datos de la consulta son inválidos.");
        }

        if (request.FechaHora.Value <= DateTime.Now)
            return ConsultaOperationResult.ValidationError("La fecha y hora de la consulta debe ser futura.");

        if (string.IsNullOrWhiteSpace(request.Motivo))
            return ConsultaOperationResult.ValidationError("El motivo de la consulta es obligatorio.");

        var afiliado = await _context.Afiliados.FindAsync(request.AfiliadoId.Value);
        if (afiliado == null)
            return ConsultaOperationResult.NotFound("Afiliado no encontrado.");

        if (afiliado.Bloqueado)
        {
            return ConsultaOperationResult.ValidationError(
                "El afiliado se encuentra bloqueado para agendar consultas.");
        }

        var profesional = await _context.Profesionales.FindAsync(request.ProfesionalId.Value);
        if (profesional == null)
            return ConsultaOperationResult.NotFound("Profesional no encontrado.");

        var consultaConflicto = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == profesional.Id &&
            c.FechaHora == request.FechaHora.Value &&
            c.Estado != EstadoConsulta.Cancelado);
        if (consultaConflicto)
        {
            return ConsultaOperationResult.ValidationError(
                "El profesional ya tiene una consulta en ese horario.");
        }

        if (profesional.Especialidad == EspecialidadNutricion &&
            request.Modalidad == ModalidadConsulta.Presencial)
        {
            var consultasQueConsumenCupo = _context.Consultas
                .AsNoTracking()
                .Where(c => c.AfiliadoId == afiliado.Id &&
                            c.Modalidad == ModalidadConsulta.Presencial &&
                            c.Estado != EstadoConsulta.Cancelado &&
                            c.Profesional!.Especialidad == EspecialidadNutricion &&
                            c.FechaHora.Year == request.FechaHora.Value.Year);

            var consultasAnuales = await consultasQueConsumenCupo.CountAsync();
            if (consultasAnuales >= CupoAnualNutricion)
            {
                return ConsultaOperationResult.ValidationError(
                    "El afiliado ya utilizó las 6 consultas presenciales de nutrición disponibles para este año.",
                    "CUPO_NUTRICION_ANUAL_AGOTADO");
            }

            var yaTieneConsultaEseMes = await consultasQueConsumenCupo.AnyAsync(c =>
                c.FechaHora.Month == request.FechaHora.Value.Month);
            if (yaTieneConsultaEseMes)
            {
                return ConsultaOperationResult.ValidationError(
                    "El afiliado ya tiene una consulta presencial de nutrición en ese mes.",
                    "CUPO_NUTRICION_MENSUAL_AGOTADO");
            }
        }

        var consulta = new Consulta
        {
            AfiliadoId = afiliado.Id,
            ProfesionalId = profesional.Id,
            FechaHora = request.FechaHora.Value,
            Modalidad = request.Modalidad.Value,
            Motivo = request.Motivo.Trim(),
            FechaCreacion = DateTime.UtcNow,
            Estado = EstadoConsulta.Pendiente
        };

        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        return ConsultaOperationResult.Success(consulta);
    }

    public async Task<ConsultaOperationResult> CancelarAsync(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null)
            return ConsultaOperationResult.NotFound("Consulta no encontrada.");

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
        {
            return ConsultaOperationResult.ValidationError(
                "Solo se pueden cancelar consultas pendientes o confirmadas.");
        }

        if (consulta.FechaHora <= DateTime.Now.AddHours(24))
        {
            return ConsultaOperationResult.ValidationError(
                "No se puede cancelar con menos de 24 horas de anticipación.");
        }

        consulta.Estado = EstadoConsulta.Cancelado;
        await _context.SaveChangesAsync();
        return ConsultaOperationResult.Success(consulta);
    }

    public async Task<ConsultaOperationResult> MarcarInasistenciaAsync(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null)
            return ConsultaOperationResult.NotFound("Consulta no encontrada.");

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
        {
            return ConsultaOperationResult.ValidationError(
                "Solo se puede registrar una inasistencia sobre una consulta pendiente o confirmada.");
        }

        if (consulta.FechaHora > DateTime.Now)
        {
            return ConsultaOperationResult.ValidationError(
                "No se puede registrar una inasistencia sobre una consulta futura.");
        }

        consulta.Estado = EstadoConsulta.Inasistencia;
        await _context.SaveChangesAsync();
        return ConsultaOperationResult.Success(consulta);
    }

    public async Task<ConsultaOperationResult> RegistrarAtencionAsync(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null)
            return ConsultaOperationResult.NotFound("Consulta no encontrada.");

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
        {
            return ConsultaOperationResult.ValidationError(
                "Solo se puede registrar la atención de una consulta pendiente o confirmada.");
        }

        if (consulta.FechaHora > DateTime.Now)
        {
            return ConsultaOperationResult.ValidationError(
                "No se puede registrar la atención de una consulta futura.");
        }

        if (!consulta.FechaHora.IsInCurrentYear())
        {
            return ConsultaOperationResult.ValidationError(
                "Solo se pueden registrar atenciones de consultas del año en curso.");
        }

        consulta.Estado = EstadoConsulta.Atendido;
        await _context.SaveChangesAsync();
        return ConsultaOperationResult.Success(consulta);
    }

    public async Task<ConsultaOperationResult> ConfirmarAsync(int id, ActualizarEstadoRequest request)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null)
            return ConsultaOperationResult.NotFound("Consulta no encontrada.");

        if (request.Estado != EstadoConsulta.Confirmado)
        {
            return ConsultaOperationResult.ValidationError(
                "Este endpoint solo permite confirmar consultas.");
        }

        if (consulta.Estado != EstadoConsulta.Pendiente)
        {
            return ConsultaOperationResult.ValidationError(
                "Solo se pueden confirmar consultas pendientes.");
        }

        consulta.Estado = EstadoConsulta.Confirmado;
        await _context.SaveChangesAsync();
        return ConsultaOperationResult.Success(consulta);
    }
}
