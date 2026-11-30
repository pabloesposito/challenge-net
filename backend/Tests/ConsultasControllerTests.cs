using System.Text.Json;
using ConsultasPlan.Contracts;
using ConsultasPlan.Controllers;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ConsultasPlan.Tests;

public class ConsultasControllerTests
{
    [Fact]
    public async Task CrearConsulta_DebeRechazarCuandoAlcanzaElCupoAnual()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var fechaSolicitada = FechaFutura();

        for (var mes = 1; mes <= 6; mes++)
        {
            await database.CrearConsultaAsync(
                afiliado,
                nutricionista,
                new DateTime(fechaSolicitada.Year, mes, 10, 10, 0, 0),
                EstadoConsulta.Atendido,
                ModalidadConsulta.Presencial);
        }

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, nutricionista, fechaSolicitada));

        AssertBadRequest(result, "CUPO_NUTRICION_ANUAL_AGOTADO");
    }

    [Fact]
    public async Task CrearConsulta_DebeRechazarUnaSegundaConsultaEnElMismoMes()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var fechaSolicitada = FechaFutura();

        await database.CrearConsultaAsync(
            afiliado,
            nutricionista,
            new DateTime(fechaSolicitada.Year, fechaSolicitada.Month, 1, 10, 0, 0),
            EstadoConsulta.Atendido,
            ModalidadConsulta.Presencial);

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, nutricionista, fechaSolicitada));

        AssertBadRequest(result, "CUPO_NUTRICION_MENSUAL_AGOTADO");
    }

    [Fact]
    public async Task CrearConsulta_DebePermitirModalidadVirtualAunqueElCupoPresencialEsteAgotado()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var fechaSolicitada = FechaFutura();

        for (var mes = 1; mes <= 6; mes++)
        {
            await database.CrearConsultaAsync(
                afiliado,
                nutricionista,
                new DateTime(fechaSolicitada.Year, mes, 10, 10, 0, 0),
                EstadoConsulta.Atendido,
                ModalidadConsulta.Presencial);
        }

        var result = await database.Controller.CrearConsulta(
            Solicitud(afiliado, nutricionista, fechaSolicitada, ModalidadConsulta.Virtual));

        Assert.IsType<CreatedAtActionResult>(result);
    }

    [Fact]
    public async Task CrearConsulta_DebeIgnorarConsultasCanceladasParaElCupo()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var fechaSolicitada = FechaFutura();

        for (var mes = 1; mes <= 6; mes++)
        {
            await database.CrearConsultaAsync(
                afiliado,
                nutricionista,
                new DateTime(fechaSolicitada.Year, mes, 10, 10, 0, 0),
                EstadoConsulta.Cancelado,
                ModalidadConsulta.Presencial);
        }

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, nutricionista, fechaSolicitada));

        Assert.IsType<CreatedAtActionResult>(result);
    }

    [Fact]
    public async Task CrearConsulta_DebePermitirOtraEspecialidadAunqueElCupoNutricionalEsteAgotado()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var clinico = await database.CrearProfesionalAsync("Clínica Médica");
        var fechaSolicitada = FechaFutura();

        for (var mes = 1; mes <= 6; mes++)
        {
            await database.CrearConsultaAsync(
                afiliado,
                nutricionista,
                new DateTime(fechaSolicitada.Year, mes, 10, 10, 0, 0),
                EstadoConsulta.Atendido,
                ModalidadConsulta.Presencial);
        }

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, clinico, fechaSolicitada));

        Assert.IsType<CreatedAtActionResult>(result);
    }

    [Fact]
    public async Task CrearConsulta_DebeIgnorarConsultasDelAnioAnteriorParaElCupo()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var nutricionista = await database.CrearProfesionalAsync("Nutrición");
        var fechaSolicitada = FechaFutura();

        for (var mes = 1; mes <= 6; mes++)
        {
            await database.CrearConsultaAsync(
                afiliado,
                nutricionista,
                new DateTime(fechaSolicitada.Year - 1, mes, 10, 10, 0, 0),
                EstadoConsulta.Atendido,
                ModalidadConsulta.Presencial);
        }

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, nutricionista, fechaSolicitada));

        Assert.IsType<CreatedAtActionResult>(result);
    }

    [Fact]
    public async Task CrearConsulta_DebeRechazarUnAfiliadoBloqueado()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync(bloqueado: true);
        var profesional = await database.CrearProfesionalAsync("Nutrición");

        var result = await database.Controller.CrearConsulta(Solicitud(afiliado, profesional, FechaFutura()));

        AssertBadRequest(result, "El afiliado se encuentra bloqueado");
    }

    [Fact]
    public async Task CrearConsulta_DebeRechazarUnaFechaPasada()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var profesional = await database.CrearProfesionalAsync("Clínica Médica");

        var result = await database.Controller.CrearConsulta(
            Solicitud(afiliado, profesional, DateTime.Now.AddMinutes(-1)));

        AssertBadRequest(result, "La fecha y hora de la consulta debe ser futura");
    }

    [Fact]
    public async Task CrearConsulta_DebeRechazarUnMotivoVacio()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var profesional = await database.CrearProfesionalAsync("Clínica Médica");

        var result = await database.Controller.CrearConsulta(
            Solicitud(afiliado, profesional, FechaFutura(), motivo: "   "));

        AssertBadRequest(result, "El motivo de la consulta es obligatorio");
    }

    [Fact]
    public async Task CancelarConsulta_DebeRechazarConMenosDe24HorasDeAnticipacion()
    {
        await using var database = await TestDatabase.CreateAsync();
        var afiliado = await database.CrearAfiliadoAsync();
        var profesional = await database.CrearProfesionalAsync("Clínica Médica");
        var consulta = await database.CrearConsultaAsync(
            afiliado,
            profesional,
            DateTime.Now.AddHours(23),
            EstadoConsulta.Pendiente,
            ModalidadConsulta.Presencial);

        var result = await database.Controller.CancelarConsulta(consulta.Id);

        AssertBadRequest(result, "No se puede cancelar con menos de 24 horas");
    }

    private static DateTime FechaFutura() => DateTime.Now.AddDays(10).Date.AddHours(10);

    private static CrearConsultaRequest Solicitud(
        Afiliado afiliado,
        Profesional profesional,
        DateTime fechaHora,
        ModalidadConsulta modalidad = ModalidadConsulta.Presencial,
        string motivo = "Control médico") =>
        new()
        {
            AfiliadoId = afiliado.Id,
            ProfesionalId = profesional.Id,
            FechaHora = fechaHora,
            Modalidad = modalidad,
            Motivo = motivo
        };

    private static void AssertBadRequest(IActionResult result, string expectedMessage)
    {
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var response = JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains(expectedMessage, response);
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        private TestDatabase(SqliteConnection connection, AppDbContext context)
        {
            _connection = connection;
            Context = context;
            Controller = new ConsultasController(new ConsultasService(context));
        }

        public AppDbContext Context { get; }
        public ConsultasController Controller { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            var context = new AppDbContext(options);
            await context.Database.EnsureCreatedAsync();

            return new TestDatabase(connection, context);
        }

        public async Task<Afiliado> CrearAfiliadoAsync(bool bloqueado = false)
        {
            var afiliado = new Afiliado
            {
                NombreCompleto = "Afiliado de prueba",
                DNI = Guid.NewGuid().ToString("N"),
                Email = "afiliado@example.com",
                Telefono = "1100000000",
                Bloqueado = bloqueado,
                createdAt = DateTime.UtcNow,
                isActive = true
            };

            Context.Afiliados.Add(afiliado);
            await Context.SaveChangesAsync();
            return afiliado;
        }

        public async Task<Profesional> CrearProfesionalAsync(string especialidad)
        {
            var sede = new Sede { Nombre = $"Sede {Guid.NewGuid():N}", Direccion = "Dirección de prueba" };
            Context.Sedes.Add(sede);
            await Context.SaveChangesAsync();

            var profesional = new Profesional
            {
                NombreCompleto = "Profesional de prueba",
                Especialidad = especialidad,
                SedeId = sede.Id
            };

            Context.Profesionales.Add(profesional);
            await Context.SaveChangesAsync();
            return profesional;
        }

        public async Task<Consulta> CrearConsultaAsync(
            Afiliado afiliado,
            Profesional profesional,
            DateTime fechaHora,
            EstadoConsulta estado,
            ModalidadConsulta modalidad)
        {
            var consulta = new Consulta
            {
                AfiliadoId = afiliado.Id,
                ProfesionalId = profesional.Id,
                FechaHora = fechaHora,
                Estado = estado,
                Modalidad = modalidad,
                FechaCreacion = DateTime.UtcNow,
                Motivo = "Consulta de prueba"
            };

            Context.Consultas.Add(consulta);
            await Context.SaveChangesAsync();
            return consulta;
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
