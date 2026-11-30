using ConsultasPlan.Contracts;
using ConsultasPlan.Services;
using Microsoft.AspNetCore.Mvc;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private readonly ConsultasService _consultasService;

    public ConsultasController(ConsultasService consultasService)
    {
        _consultasService = consultasService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _consultasService.GetAllAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await _consultasService.GetByIdAsync(id);
        return consulta == null ? NotFound() : Ok(consulta);
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] CrearConsultaRequest request)
    {
        var result = await _consultasService.CrearAsync(request);
        if (!result.IsSuccess)
            return Error(result);

        var consulta = result.Consulta!;
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta);
    }

    [HttpPatch("{id}/cancelar")]
    public async Task<IActionResult> CancelarConsulta(int id)
    {
        var result = await _consultasService.CancelarAsync(id);
        return result.IsSuccess ? Ok(result.Consulta) : Error(result);
    }

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id)
    {
        var result = await _consultasService.MarcarInasistenciaAsync(id);
        return result.IsSuccess ? Ok(result.Consulta) : Error(result);
    }

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id)
    {
        var result = await _consultasService.RegistrarAtencionAsync(id);
        return result.IsSuccess ? Ok(result.Consulta) : Error(result);
    }

    [HttpPut("{id}/estado")]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request)
    {
        var result = await _consultasService.ConfirmarAsync(id, request);
        return result.IsSuccess ? Ok(result.Consulta) : Error(result);
    }

    private IActionResult Error(ConsultaOperationResult result)
    {
        if (result.Type == ConsultaOperationResultType.NotFound)
            return NotFound(new { mensaje = result.Mensaje });

        return string.IsNullOrWhiteSpace(result.Codigo)
            ? BadRequest(new { mensaje = result.Mensaje })
            : BadRequest(new { codigo = result.Codigo, mensaje = result.Mensaje });
    }
}
