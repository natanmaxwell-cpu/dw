using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PortalTarefas.Web.Data;

namespace PortalTarefas.Web.ViewComponents;

public class ResumoTarefasViewComponent : ViewComponent
{
    private readonly AppDbContext _context;

    public ResumoTarefasViewComponent(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var total = await _context.Tarefas.CountAsync();
        var concluidas = await _context.Tarefas.CountAsync(t => t.Concluida);

        var resumo = new ResumoTarefas
        {
            Total = total,
            Concluidas = concluidas,
            Pendentes = total - concluidas
        };

        return View(resumo);
    }
}

public class ResumoTarefas
{
    public int Total { get; set; }
    public int Concluidas { get; set; }
    public int Pendentes { get; set; }
}
