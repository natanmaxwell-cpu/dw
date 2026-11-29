using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PortalTarefas.Web.Data;
using PortalTarefas.Web.Dtos;
using PortalTarefas.Web.Models;

namespace PortalTarefas.Web.Controllers;

[ApiController]
[Route("api/tarefas")]
[Produces("application/json")]
public class TarefasApiController : ControllerBase
{
    private readonly AppDbContext _db;

    public TarefasApiController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(typeof(TarefaPaginadaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanho = 10,
        [FromQuery] string? ordenarPor = "id",
        [FromQuery] string? direcao = "asc",
        [FromQuery] bool? concluida = null,
        [FromQuery] string? busca = null)
    {
        if (pagina < 1 || tamanho < 1 || tamanho > 100)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Parâmetros de paginação inválidos.",
                detail: "A página deve ser maior que zero e o tamanho deve estar entre 1 e 100.");
        }

        var camposPermitidos = new[] { "id", "titulo", "prazo", "concluida" };

        if (!camposPermitidos.Contains(ordenarPor?.ToLowerInvariant()))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Campo de ordenação inválido.",
                detail: "Utilize id, titulo, prazo ou concluida.");
        }

        if (direcao?.ToLowerInvariant() is not ("asc" or "desc"))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Direção de ordenação inválida.",
                detail: "Utilize asc ou desc.");
        }

        var consulta = _db.Tarefas.AsNoTracking();

        if (concluida.HasValue)
            consulta = consulta.Where(t => t.Concluida == concluida.Value);

        if (!string.IsNullOrWhiteSpace(busca))
            consulta = consulta.Where(t => t.Titulo.Contains(busca));

        var totalRegistros = await consulta.CountAsync();

        IOrderedQueryable<Tarefa> ordenada =
            (ordenarPor?.ToLowerInvariant(), direcao?.ToLowerInvariant()) switch
            {
                ("titulo", "desc") => consulta.OrderByDescending(t => t.Titulo),
                ("titulo", _) => consulta.OrderBy(t => t.Titulo),
                ("prazo", "desc") => consulta.OrderByDescending(t => t.Prazo),
                ("prazo", _) => consulta.OrderBy(t => t.Prazo),
                ("concluida", "desc") => consulta.OrderByDescending(t => t.Concluida),
                ("concluida", _) => consulta.OrderBy(t => t.Concluida),
                ("id", "desc") => consulta.OrderByDescending(t => t.Id),
                _ => consulta.OrderBy(t => t.Id)
            };

        var dados = await ordenada
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .Select(t => new TarefaResumoDto
            {
                Id = t.Id,
                Titulo = t.Titulo,
                Concluida = t.Concluida,
                Prazo = t.Prazo
            })
            .ToListAsync();

        return Ok(new TarefaPaginadaDto
        {
            Pagina = pagina,
            Tamanho = tamanho,
            TotalRegistros = totalRegistros,
            TotalPaginas = (int)Math.Ceiling(totalRegistros / (double)tamanho),
            Dados = dados
        });
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TarefaDetalheDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obter(int id)
    {
        var tarefa = await _db.Tarefas
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (tarefa == null)
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Tarefa não encontrada.");

        return Ok(new TarefaDetalheDto
        {
            Id = tarefa.Id,
            Titulo = tarefa.Titulo,
            Concluida = tarefa.Concluida,
            Prazo = tarefa.Prazo,
            RowVersion = Convert.ToBase64String(tarefa.RowVersion)
        });
    }

    [HttpPost]
    [ProducesResponseType(typeof(TarefaDetalheDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Criar(CriarTarefaDto dto)
    {
        var tarefa = new Tarefa
        {
            Titulo = dto.Titulo,
            Concluida = dto.Concluida,
            Prazo = dto.Prazo
        };

        _db.Tarefas.Add(tarefa);
        await _db.SaveChangesAsync();

        var resultado = new TarefaDetalheDto
        {
            Id = tarefa.Id,
            Titulo = tarefa.Titulo,
            Concluida = tarefa.Concluida,
            Prazo = tarefa.Prazo,
            RowVersion = Convert.ToBase64String(tarefa.RowVersion)
        };

        return CreatedAtAction(
            nameof(Obter),
            new { id = tarefa.Id },
            resultado);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(TarefaDetalheDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Atualizar(
        int id,
        AtualizarTarefaDto dto)
    {
        var tarefa = await _db.Tarefas
            .FirstOrDefaultAsync(t => t.Id == id);

        if (tarefa == null)
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Tarefa não encontrada.");

        var versaoEnviada = Convert.FromBase64String(dto.RowVersion);

        if (!tarefa.RowVersion.SequenceEqual(versaoEnviada))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Conflito de concorrência.",
                detail: "A tarefa foi modificada por outra operação.");
        }

        _db.Entry(tarefa)
            .Property(t => t.RowVersion)
            .OriginalValue = versaoEnviada;

        tarefa.Titulo = dto.Titulo;
        tarefa.Concluida = dto.Concluida;
        tarefa.Prazo = dto.Prazo;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Conflito de concorrência.",
                detail: "A tarefa foi modificada por outra operação.");
        }

        return Ok(new TarefaDetalheDto
        {
            Id = tarefa.Id,
            Titulo = tarefa.Titulo,
            Concluida = tarefa.Concluida,
            Prazo = tarefa.Prazo,
            RowVersion = Convert.ToBase64String(tarefa.RowVersion)
        });
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Excluir(int id)
    {
        var tarefa = await _db.Tarefas.FindAsync(id);

        if (tarefa == null)
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Tarefa não encontrada.");

        _db.Tarefas.Remove(tarefa);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
