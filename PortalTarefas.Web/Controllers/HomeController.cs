using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PortalTarefas.Web.Data;
using PortalTarefas.Web.Models;

namespace PortalTarefas.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var tarefas = await _context.Tarefas
            .AsNoTracking()
            .ToListAsync();

        return View(tarefas);
    }

    public async Task<IActionResult> Detalhes(int id)
    {
        var tarefa = await _context.Tarefas
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (tarefa == null)
            return NotFound();

        return View(tarefa);
    }

    [HttpGet]
    public IActionResult Criar()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Criar(Tarefa tarefa)
    {
        if (!ModelState.IsValid)
            return View(tarefa);

        _context.Tarefas.Add(tarefa);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    public IActionResult Erro()
    {
        return Content("Ocorreu um erro ao processar sua solicitação.");
    }
}
