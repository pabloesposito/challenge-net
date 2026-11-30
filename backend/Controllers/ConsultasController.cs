using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Contracts;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Helpers;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private const string EspecialidadNutricion = "Nutrición";
    private const int CupoAnualNutricion = 6;

    private readonly AppDbContext _context;

    public ConsultasController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .ToListAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (consulta == null) return NotFound();
        return Ok(consulta);
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] CrearConsultaRequest request)
    {
        if (request.AfiliadoId is null or <= 0 ||
            request.ProfesionalId is null or <= 0 ||
            request.FechaHora is null ||
            request.Modalidad is null)
        {
            return BadRequest(new { mensaje = "Los datos de la consulta son inválidos." });
        }

        if (request.FechaHora.Value <= DateTime.Now)
            return BadRequest(new { mensaje = "La fecha y hora de la consulta debe ser futura." });

        if (string.IsNullOrWhiteSpace(request.Motivo))
            return BadRequest(new { mensaje = "El motivo de la consulta es obligatorio." });

        var afiliado = await _context.Afiliados.FindAsync(request.AfiliadoId.Value);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        if (afiliado.Bloqueado)
            return BadRequest(new { mensaje = "El afiliado se encuentra bloqueado para agendar consultas." });

        var profesional = await _context.Profesionales.FindAsync(request.ProfesionalId.Value);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        var consultaConflicto = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == profesional.Id &&
            c.FechaHora == request.FechaHora.Value &&
            c.Estado != EstadoConsulta.Cancelado);
        if (consultaConflicto)
            return BadRequest(new { mensaje = "El profesional ya tiene una consulta en ese horario." });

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
                return BadRequest(new
                {
                    codigo = "CUPO_NUTRICION_ANUAL_AGOTADO",
                    mensaje = "El afiliado ya utilizó las 6 consultas presenciales de nutrición disponibles para este año."
                });
            }

            var yaTieneConsultaEseMes = await consultasQueConsumenCupo.AnyAsync(c =>
                c.FechaHora.Month == request.FechaHora.Value.Month);
            if (yaTieneConsultaEseMes)
            {
                return BadRequest(new
                {
                    codigo = "CUPO_NUTRICION_MENSUAL_AGOTADO",
                    mensaje = "El afiliado ya tiene una consulta presencial de nutrición en ese mes."
                });
            }
        }

        var consulta = new Consulta
        {
            AfiliadoId = afiliado.Id,
            ProfesionalId = profesional.Id,
            FechaHora = request.FechaHora.Value,
            Modalidad = request.Modalidad.Value,
            Motivo = request.Motivo?.Trim() ?? string.Empty,
            FechaCreacion = DateTime.UtcNow,
            Estado = EstadoConsulta.Pendiente
        };

        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta);
    }

    [HttpPatch("{id}/cancelar")]
    public async Task<IActionResult> CancelarConsulta(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
            return BadRequest(new { mensaje = "Solo se pueden cancelar consultas pendientes o confirmadas." });

        if (consulta.FechaHora <= DateTime.Now.AddHours(24))
            return BadRequest(new { mensaje = "No se puede cancelar con menos de 24 horas de anticipación." });

        consulta.Estado = EstadoConsulta.Cancelado;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
            return BadRequest(new { mensaje = "Solo se puede registrar una inasistencia sobre una consulta pendiente o confirmada." });

        if (consulta.FechaHora > DateTime.Now)
            return BadRequest(new { mensaje = "No se puede registrar una inasistencia sobre una consulta futura." });

        consulta.Estado = EstadoConsulta.Inasistencia;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (consulta.Estado is not (EstadoConsulta.Pendiente or EstadoConsulta.Confirmado))
            return BadRequest(new { mensaje = "Solo se puede registrar la atención de una consulta pendiente o confirmada." });

        if (consulta.FechaHora > DateTime.Now)
            return BadRequest(new { mensaje = "No se puede registrar la atención de una consulta futura." });

        if (!consulta.FechaHora.IsInCurrentYear())
            return BadRequest(new { mensaje = "Solo se pueden registrar atenciones de consultas del año en curso." });

        consulta.Estado = EstadoConsulta.Atendido;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPut("{id}/estado")]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (request.Estado != EstadoConsulta.Confirmado)
            return BadRequest(new { mensaje = "Este endpoint solo permite confirmar consultas." });

        if (consulta.Estado != EstadoConsulta.Pendiente)
            return BadRequest(new { mensaje = "Solo se pueden confirmar consultas pendientes." });

        consulta.Estado = EstadoConsulta.Confirmado;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }
}

public class ActualizarEstadoRequest
{
    public EstadoConsulta Estado { get; set; }
}
